using Microsoft.EntityFrameworkCore;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Admin.Infrastructure.Operations;

/// <summary>Uses the SharedKernel inspection and poison APIs, plus model-mapped body columns, on the Admin write context.</summary>
/// <param name="database">The Admin write context that maps the outbox and the Catalog transport.</param>
internal sealed class SharedKernelMessagingStorage(AdminWriteDbContext database) : IMessagingStorage
{
    private const int MaximumDeliveries = 100;

    /// <inheritdoc />
    public async ValueTask<StoredMessageBody?> ReadOutboxBody(string eventId, CancellationToken ct) =>
        await database.Database.SqlQueryRaw<StoredMessageBody>(MessagingBodySql.CreateOutboxLookup(database.Model), eventId)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async ValueTask<StoredMessageBody?> ReadCatalogDeliveryBody(string eventId, CancellationToken ct) =>
        await database.Database.SqlQueryRaw<StoredMessageBody>(
                MessagingBodySql.CreateTransportLookup(database.Model), IntegrationEventConsumerNames.Catalog, eventId)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async ValueTask<OutboxDeliveryRowDto?> ReadRetainedOutbox(string eventId, CancellationToken ct)
    {
        var outbox = await IntegrationEventDeliveryInspection.ReadRetainedOutbox(database, eventId, ct).ConfigureAwait(false);
        if (outbox is null)
        {
            return null;
        }

        // Retained publication metadata omits the workflow; the pending reader still carries it before publication.
        var pending = await IntegrationEventDeliveryInspection.ReadOutbox(
            database, new IntegrationEventDeliveryFilter(eventId, null, null), MaximumDeliveries, cursor: null, ct).ConfigureAwait(false);
        return new OutboxDeliveryRowDto
        {
            StorageId = outbox.StorageId,
            EventId = outbox.EventId,
            EventType = outbox.EventType,
            WorkflowCorrelationId = pending.Entries.FirstOrDefault(row => row.StorageId == outbox.StorageId)?.WorkflowCorrelationId,
            RecordedAt = outbox.RecordedAt,
            Attempts = outbox.FailedAttempts,
            LastAttemptAt = outbox.LastAttemptAt,
            NextAttemptAt = outbox.NextAttemptAt,
            PublishedAt = outbox.PublishedAt,
        };
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<CatalogDeliveryRowDto>> ReadCatalogDeliveries(string eventId, CancellationToken ct)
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

    /// <inheritdoc />
    public async ValueTask<bool> ReleaseTerminalCatalogDelivery(string eventId, DateTimeOffset releasedAt, CancellationToken ct) =>
        await IntegrationEventTransportPoison.ReleasePoisoned(
            database, IntegrationEventConsumerNames.Catalog, eventId, releasedAt, ct).ConfigureAwait(false);
}
