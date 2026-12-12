using System.Diagnostics;
using SharedKernel.Idempotency;
using SharedKernel.BuildingBlocks;
using SharedKernel.Messaging.IntegrationEvents;

namespace ViajantesTurismo.Catalog.Application.IntegrationEvents;

/// <summary>
/// Applies inbox-style idempotency around Catalog integration event handlers.
/// </summary>
/// <typeparam name="TIntegrationEvent">The integration event type.</typeparam>
public sealed class IdempotentIntegrationHandler<TIntegrationEvent>(
    IIntegrationEventHandler<TIntegrationEvent> inner,
    IIdempotencyStore idempotencyStore,
    TimeProvider timeProvider,
    ICatalogInboxDuplicateRecorder duplicateRecorder) : IIntegrationEventHandler<TIntegrationEvent>
    where TIntegrationEvent : IIntegrationEvent
{
    private static readonly IdempotencyScope Scope = IdempotencyScope.From(
        $"{ICatalogInboxDuplicateRecorder.ScopePrefix}{TIntegrationEvent.EventType}.v{TIntegrationEvent.EventVersion}");

    // Only a completed delivery blocks a later one. A failed attempt leaves its entry started, and a hold would make the
    // inbox spend its attempts without running the handler.
    private static readonly TimeSpan NoExclusiveHold = TimeSpan.Zero;

    /// <inheritdoc />
    public async ValueTask Handle(TIntegrationEvent integrationEvent, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        using var activity = CatalogTelemetry.ActivitySource.StartActivity(
            CatalogTelemetry.ActivityIntegrationEventHandle,
            ActivityKind.Consumer);
        activity?.SetTag(CatalogTelemetry.TagBoundedContext, "catalog");
        activity?.SetTag(CatalogTelemetry.TagIntegrationEventType, TIntegrationEvent.EventType);
        activity?.SetTag(CatalogTelemetry.TagIntegrationEventVersion, TIntegrationEvent.EventVersion);

        var operation = new IdempotencyOperation(Scope, IdempotencyKey.From(integrationEvent.EventId.ToString("N")));
        try
        {
            var startResult = await idempotencyStore.TryStart(
                operation,
                timeProvider.GetUtcNow(),
                NoExclusiveHold,
                ct);
            if (!startResult.Started)
            {
                if (startResult.ExistingEntry?.State is not IdempotencyEntryState.Completed)
                {
                    throw new InvalidOperationException(
                        $"Integration event '{integrationEvent.EventId}' is already being processed.");
                }

                try
                {
                    await duplicateRecorder.Record(operation.Scope, integrationEvent.EventId, timeProvider.GetUtcNow(), ct);
                }
                catch (Exception exception) when (exception.ShouldHandleAsFailure(ct))
                {
                    CatalogTelemetry.IdempotencyOperations.Add(
                        1, new KeyValuePair<string, object?>(CatalogTelemetry.TagOutcome, CatalogTelemetry.OutcomeDuplicateObservationFailed));
                }

                SetOutcome(activity, CatalogTelemetry.OutcomeSkipped);
                activity?.SetTag(CatalogTelemetry.TagIdempotencyOutcome, CatalogTelemetry.OutcomeSkipped);
                CatalogTelemetry.IdempotencyOperations.Add(1, CreateEventTags(CatalogTelemetry.OutcomeSkipped));
                CatalogTelemetry.IntegrationEvents.Add(1, CreateEventTags(CatalogTelemetry.OutcomeSkipped));

                return;
            }

            activity?.SetTag(CatalogTelemetry.TagIdempotencyOutcome, CatalogTelemetry.OutcomeAcquired);
            CatalogTelemetry.IdempotencyOperations.Add(1, CreateEventTags(CatalogTelemetry.OutcomeAcquired));

            await inner.Handle(integrationEvent, ct);
            await idempotencyStore.Complete(operation, timeProvider.GetUtcNow(), integrationEvent.EventId.ToString("N"), ct);

            SetOutcome(activity, CatalogTelemetry.OutcomeSuccess);
            activity?.SetTag(CatalogTelemetry.TagIdempotencyOutcome, CatalogTelemetry.OutcomeCompleted);
            CatalogTelemetry.IdempotencyOperations.Add(1, CreateEventTags(CatalogTelemetry.OutcomeCompleted));
            CatalogTelemetry.IntegrationEvents.Add(1, CreateEventTags(CatalogTelemetry.OutcomeSuccess));
        }
        catch (OperationCanceledException ex)
        {
            if (!ex.ShouldHandleAsFailure(ct))
            {
                throw;
            }

            SetError(activity, ex);
            CatalogTelemetry.IdempotencyOperations.Add(1, CreateEventTags(CatalogTelemetry.OutcomeError));
            CatalogTelemetry.IntegrationEvents.Add(1, CreateEventTags(CatalogTelemetry.OutcomeError));

            throw;
        }
        catch (Exception ex)
        {
            SetError(activity, ex);
            CatalogTelemetry.IdempotencyOperations.Add(1, CreateEventTags(CatalogTelemetry.OutcomeError));
            CatalogTelemetry.IntegrationEvents.Add(1, CreateEventTags(CatalogTelemetry.OutcomeError));

            throw;
        }
    }

    private static TagList CreateEventTags(string outcome)
    {
        return
        [
            new(CatalogTelemetry.TagIntegrationEventType, TIntegrationEvent.EventType),
            new(CatalogTelemetry.TagOutcome, outcome),
        ];
    }

    private static void SetOutcome(Activity? activity, string outcome)
    {
        activity?.SetTag(CatalogTelemetry.TagOutcome, outcome);
        activity?.SetStatus(ActivityStatusCode.Ok);
    }

    private static void SetError(Activity? activity, Exception exception)
    {
        activity?.SetTag(CatalogTelemetry.TagOutcome, CatalogTelemetry.OutcomeError);
        activity?.SetTag(CatalogTelemetry.TagErrorType, exception.GetType().Name);
        activity?.SetStatus(ActivityStatusCode.Error);
    }
}
