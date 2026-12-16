using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using SharedKernel.EventSourcing;
using SharedKernel.Testing.Idempotency;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

public static class CatalogTelemetryTestsHelpers
{
    public static ActivityListener CreateActivityListener(ConcurrentQueue<Activity> stoppedActivities)
    {
        ArgumentNullException.ThrowIfNull(stoppedActivities);

        var expectedSource = CatalogTelemetry.ActivitySource;
        var listener = new ActivityListener
        {
            ShouldListenTo = source => ReferenceEquals(source, expectedSource),
            Sample = static (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = stoppedActivities.Enqueue,
        };

        ActivitySource.AddActivityListener(listener);
        return listener;
    }

    public static Activity StartRootActivity()
    {
        var activity = new Activity("test.root");
        activity.Start();

        return activity;
    }

    public static Activity SingleActivity(
            ConcurrentQueue<Activity> stoppedActivities,
            Activity rootActivity,
            string operationName)
    {
        return stoppedActivities.ShouldHaveSingleItem(activity =>
            activity.TraceId == rootActivity.TraceId
            && string.Equals(activity.OperationName, operationName, StringComparison.Ordinal));
    }

    public static MeterListener CreateMeterListener(ConcurrentQueue<string> measurements)
    {
        var listener = new MeterListener
        {
            InstrumentPublished = static (instrument, listener) =>
            {
                if (string.Equals(instrument.Meter.Name, CatalogTelemetry.Name, StringComparison.Ordinal))
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            },
        };

        listener.SetMeasurementEventCallback<long>((instrument, _, _, _) => measurements.Enqueue(instrument.Name));
        listener.SetMeasurementEventCallback<double>((instrument, _, _, _) => measurements.Enqueue(instrument.Name));
        listener.Start();
        return listener;
    }

    public static bool HasTag(Activity activity, string key, object expectedValue)
    {
        ArgumentNullException.ThrowIfNull(activity);

        foreach (var tag in activity.TagObjects)
        {
            if (string.Equals(tag.Key, key, StringComparison.Ordinal) && Equals(tag.Value, expectedValue))
            {
                return true;
            }
        }

        return false;
    }

    public static EventEnvelope CreateEnvelope(long position, CatalogTourDraftCreated draftCreated, DateTimeOffset recordedAt)
    {
        ArgumentNullException.ThrowIfNull(draftCreated);

        return new EventEnvelope(
            CatalogTourStreamIds.FromAdminTourId(draftCreated.AdminTourId),
            position,
            StreamRevision.From(1),
            Guid.CreateVersion7(),
            nameof(CatalogTourDraftCreated),
            draftCreated,
            recordedAt);
    }

    /// <summary>Creates a store whose first start finds the operation already started elsewhere.</summary>
    public static InMemoryIdempotencyStore ConflictingStore()
    {
        var store = new InMemoryIdempotencyStore();
        store.ConflictNext();
        return store;
    }

    /// <summary>Creates a store that cancels every start although the caller's token is not cancelled.</summary>
    public static InMemoryIdempotencyStore UnexpectedlyCancelledStore()
    {
        var store = new InMemoryIdempotencyStore();
        store.CancelAlways(IdempotencyStoreOperation.TryStart);
        return store;
    }
}
