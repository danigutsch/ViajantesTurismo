using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>
/// Captures activities from a test host's request and document sources and from HTTP client instrumentation for
/// privacy assertions.
/// </summary>
internal sealed class DocumentPrivacyTelemetryCapture : IDisposable
{
    private readonly ConcurrentQueue<Activity> stoppedActivities = new();
    private readonly ActivitySource parentSource = new($"document-privacy-test-{Guid.CreateVersion7():N}");
    private readonly ActivityListener listener;

    /// <summary>Starts an activity listener that records stopped activities.</summary>
    /// <param name="hostingSource">The test host's ASP.NET Core request source, resolved from its services.</param>
    /// <param name="documentSource">The test host's document operation source, when the test records it.</param>
    public DocumentPrivacyTelemetryCapture(ActivitySource hostingSource, ActivitySource? documentSource = null)
    {
        listener = new ActivityListener
        {
            ShouldListenTo = source =>
                ReferenceEquals(source, parentSource)
                || ReferenceEquals(source, hostingSource)
                || ReferenceEquals(source, documentSource)
                || source.Name.StartsWith("System.Net.Http", StringComparison.Ordinal),
            Sample = static (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            SampleUsingParentId = static (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => stoppedActivities.Enqueue(activity),
        };
        ActivitySource.AddActivityListener(listener);
    }

    /// <summary>Starts the parent activity that correlates a test request with captured telemetry.</summary>
    public Activity StartParent() =>
        parentSource.StartActivity("document-privacy-request")
        ?? throw new InvalidOperationException("The document privacy parent activity was not created.");

    /// <summary>Returns operation spans from the test host's document source.</summary>
    public Activity[] DocumentOperations() =>
        [.. stoppedActivities.Where(activity => activity.OperationName == "admin.document.operation")];

    /// <summary>Returns the tags of every captured activity in the trace as key=value lines.</summary>
    public string GetCapturedText(ActivityTraceId traceId)
    {
        var values = stoppedActivities
            .Where(activity => activity.TraceId == traceId)
            .SelectMany(activity => activity.TagObjects.Select(tag => string.Concat(
                tag.Key,
                "=",
                Convert.ToString(tag.Value, CultureInfo.InvariantCulture))));
        return string.Join('\n', values);
    }

    /// <summary>Disposes the activity listener and parent source.</summary>
    public void Dispose()
    {
        listener.Dispose();
        parentSource.Dispose();
    }
}
