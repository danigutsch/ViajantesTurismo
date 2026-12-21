using System.Collections.Concurrent;
using System.Diagnostics;
using SharedKernel.HttpClients;

namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

/// <summary>Collects the outcome activities that the HTTP clients stop below one parent activity, and ignores every other activity.</summary>
internal sealed class OutcomeActivityRecording : IDisposable
{
    private readonly ConcurrentQueue<Activity> stopped = new();
    private readonly ActivityListener listener;

    /// <summary>Starts a parent activity and listens for the outcome activities that start below it.</summary>
    public OutcomeActivityRecording()
    {
        Parent = new Activity("catalog-gallery-observation-test");
        Parent.SetIdFormat(ActivityIdFormat.W3C).Start();
        var parentContext = Parent.Context;
        listener = new ActivityListener
        {
            // WHY: the mapper's source is private. Only sample this test's own request.
            ShouldListenTo = static _ => true,
            Sample = (ref options) =>
                options.Parent.TraceId == parentContext.TraceId
                && options.Parent.SpanId == parentContext.SpanId
                && string.Equals(options.Source.Name, HttpOutcomeMapper.ActivitySourceName, StringComparison.Ordinal)
                    ? ActivitySamplingResult.AllDataAndRecorded
                    : ActivitySamplingResult.None,
            ActivityStopped = stopped.Enqueue,
        };
        ActivitySource.AddActivityListener(listener);
    }

    /// <summary>Gets the activity that the observed requests run under.</summary>
    public Activity Parent
    {
        get;
    }

    /// <summary>Gets the activities that were stopped below <see cref="Parent" />.</summary>
    public IReadOnlyCollection<Activity> Stopped => stopped;

    /// <inheritdoc />
    public void Dispose()
    {
        listener.Dispose();
        Parent.Dispose();
    }
}
