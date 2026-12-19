using Microsoft.EntityFrameworkCore;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Operations;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Admin.Infrastructure.Operations;

/// <summary>Applies messaging controls to the Admin-hosted message storage and appends their private audit.</summary>
/// <param name="database">The Admin write context that maps the audit, the outbox and the Catalog transport.</param>
/// <param name="timeProvider">The clock for release and audit times.</param>
internal sealed class MessagingControlStore(AdminWriteDbContext database, TimeProvider timeProvider) : IMessagingControlStore
{
    private const int MaximumDeliveries = 100;
    private const string NotTerminal = "The Catalog delivery is not a terminal failure.";

    /// <inheritdoc />
    public async ValueTask<Result<MessagingControlResult>> Apply(ApplyMessagingControlCommand command, string reason, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var existing = await database.Set<MessagingControlAudit>().AsNoTracking()
            .SingleOrDefaultAsync(record => record.RequestId == command.Input.RequestId, ct).ConfigureAwait(false);
        if (existing is not null && !existing.Matches(command, reason))
        {
            return Result.Conflict(detail: "This messaging control request ID is already in use.").ConvertError<MessagingControlResult>();
        }

        var now = timeProvider.GetUtcNow();
        var audit = existing is null
            ? new MessagingControlAudit(command.Input.RequestId, command.Action, command.EventId, command.ActorId, reason, now)
            : null;
        return command.Action switch
        {
            MessagingControlAction.ReadOutboxBody => await Record(audit, ToBody(
                await IntegrationEventPayloadReader.ReadOutbox(
                    database, command.EventId, ContractConstants.MaxMessagingBodyLength, ct).ConfigureAwait(false),
                "No retained Admin outbox message matches this event."), ct).ConfigureAwait(false),
            MessagingControlAction.ReadCatalogDeliveryBody => await Record(audit, ToBody(
                await IntegrationEventPayloadReader.ReadTransport(
                    database, IntegrationEventConsumerNames.Catalog, command.EventId, ContractConstants.MaxMessagingBodyLength, ct)
                    .ConfigureAwait(false),
                "No unfinished Catalog delivery matches this event."), ct).ConfigureAwait(false),
            MessagingControlAction.RequeueCatalogDelivery => audit is null
                ? Result.Ok(MessagingControlResult.Completed)
                : await Requeue(audit, ct).ConfigureAwait(false),
            MessagingControlAction.ExportDiagnostics => await Record(audit, await Export(command.EventId, now, ct).ConfigureAwait(false), ct)
                .ConfigureAwait(false),
            _ => Result.NotFound(detail: "The messaging control was not found.").ConvertError<MessagingControlResult>(),
        };
    }

    private async ValueTask<Result<MessagingControlResult>> Record(
        MessagingControlAudit? audit, Result<MessagingControlResult> outcome, CancellationToken ct)
    {
        if (audit is not null && outcome.IsSuccess)
        {
            database.Set<MessagingControlAudit>().Add(audit);
            await database.SaveEntities(ct).ConfigureAwait(false);
        }

        return outcome;
    }

    private static Result<MessagingControlResult> ToBody(IntegrationEventPayloadRead read, string missing) => read switch
    {
        { Status: IntegrationEventPayloadReadStatus.Found, Metadata: { } metadata } => Result.Ok(MessagingControlResult.WithBody(
            new MessagingBodyDto
            {
                EventId = metadata.EventId,
                EventType = metadata.EventType,
                DataContentType = metadata.DataContentType,
                PayloadEncoding = metadata.PayloadEncoding.ToString(),
                Payload = read.Payload ?? string.Empty,
            })),
        { Status: IntegrationEventPayloadReadStatus.TooLarge } => Result.Conflict(
            detail: "The stored message body exceeds the readable size.").ConvertError<MessagingControlResult>(),
        _ => Result.NotFound(detail: missing).ConvertError<MessagingControlResult>(),
    };

    private async ValueTask<Result<MessagingControlResult>> Requeue(MessagingControlAudit audit, CancellationToken ct)
    {
        var deliveries = await ReadCatalogDeliveries(audit.EventId, ct).ConfigureAwait(false);
        if (deliveries.Count == 0)
        {
            return Result.NotFound(detail: "No unfinished Catalog delivery matches this event.").ConvertError<MessagingControlResult>();
        }

        if (deliveries.FirstOrDefault(static row => row.TerminalAt is not null)?.TerminalAt is not { } failure)
        {
            return Result.Conflict(detail: NotTerminal).ConvertError<MessagingControlResult>();
        }

        // WHY: The audit is stored before the release, because its unique index lets one operator release a failure. A refused release rolls the
        // audit back with the transaction.
        database.Set<MessagingControlAudit>().Add(audit with
        {
            ReleasedFailureAt = failure
        });
        await database.SaveEntities(ct).ConfigureAwait(false);
        return await IntegrationEventTransportPoison.ReleasePoisoned(
            database, IntegrationEventConsumerNames.Catalog, audit.EventId, audit.OccurredAtUtc, ct).ConfigureAwait(false)
            ? Result.Ok(MessagingControlResult.Completed)
            : Result.Conflict(detail: NotTerminal).ConvertError<MessagingControlResult>();
    }

    private async ValueTask<Result<MessagingControlResult>> Export(string eventId, DateTimeOffset exportedAt, CancellationToken ct)
    {
        var outbox = await IntegrationEventDeliveryInspection.ReadRetainedOutbox(database, eventId, ct).ConfigureAwait(false);
        var deliveries = await ReadCatalogDeliveries(eventId, ct).ConfigureAwait(false);
        return outbox is null && deliveries.Count == 0
            ? Result.NotFound(detail: "No retained outbox message or unfinished Catalog delivery matches this event.")
                .ConvertError<MessagingControlResult>()
            : Result.Ok(MessagingControlResult.WithExport(new MessagingDiagnosticsExportDto
            {
                EventId = eventId,
                ExportedAtUtc = exportedAt,
                Outbox = outbox is null ? null : new OutboxDeliveryRowDto
                {
                    StorageId = outbox.StorageId,
                    EventId = outbox.EventId,
                    EventType = outbox.EventType,
                    WorkflowCorrelationId = outbox.WorkflowCorrelationId,
                    RecordedAt = outbox.RecordedAt,
                    Attempts = outbox.FailedAttempts,
                    LastAttemptAt = outbox.LastAttemptAt,
                    NextAttemptAt = outbox.NextAttemptAt,
                    PublishedAt = outbox.PublishedAt,
                },
                CatalogDeliveries = deliveries,
            }));
    }

    private async ValueTask<IReadOnlyList<CatalogDeliveryRowDto>> ReadCatalogDeliveries(string eventId, CancellationToken ct)
    {
        var page = await IntegrationEventDeliveryInspection.ReadTransport(
            database, IntegrationEventConsumerNames.Catalog, new IntegrationEventDeliveryFilter(eventId, null, null),
            MaximumDeliveries, cursor: null, ct).ConfigureAwait(false);
        return [.. page.Entries.Select(static row => new CatalogDeliveryRowDto
        {
            StorageId = row.StorageId,
            EventId = row.EventId,
            EventType = row.EventType,
            WorkflowCorrelationId = row.WorkflowCorrelationId,
            RecordedAt = row.RecordedAt,
            Attempts = row.Attempts,
            LastAttemptAt = row.LastAttemptAt,
            NextAttemptAt = row.NextAttemptAt,
            TerminalAt = row.TerminalAt,
        })];
    }
}
