using System.Collections.Concurrent;
using System.Diagnostics;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

/// <summary>Collects the activities that the admin contract clients stop under one new root activity.</summary>
internal sealed class ClientActivityRecording : IDisposable
{
    private readonly ConcurrentQueue<Activity> stoppedActivities = new();
    private readonly ActivityListener listener;
    private readonly Activity rootActivity;

    /// <summary>Starts listening and opens the root activity that the client calls run under.</summary>
    public ClientActivityRecording()
    {
        var expectedSource = AdminContractsClientTelemetry.ActivitySource;
        listener = new ActivityListener
        {
            ShouldListenTo = source => ReferenceEquals(source, expectedSource),
            Sample = static (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = stoppedActivities.Enqueue,
        };
        ActivitySource.AddActivityListener(listener);
        rootActivity = new Activity("test.root");
        rootActivity.Start();
    }

    /// <summary>Gives the one stopped activity of an operation that ran under the root activity.</summary>
    /// <param name="operationName">The operation name of the activity.</param>
    /// <returns>The activity.</returns>
    public Activity Of(string operationName) =>
        stoppedActivities.ShouldHaveSingleItem(activity =>
            activity.TraceId == rootActivity.TraceId
            && string.Equals(activity.OperationName, operationName, StringComparison.Ordinal));

    /// <inheritdoc />
    public void Dispose()
    {
        rootActivity.Dispose();
        listener.Dispose();
    }
}
