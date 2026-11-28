using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Infrastructure.Operations;

/// <summary>Reads and releases Admin-hosted SharedKernel message storage for operator controls.</summary>
internal interface IMessagingStorage
{
    /// <summary>Reads the latest retained outbox body for the event.</summary>
    ValueTask<StoredMessageBody?> ReadOutboxBody(string eventId, CancellationToken ct);

    /// <summary>Reads the latest unfinished Catalog delivery body for the event.</summary>
    ValueTask<StoredMessageBody?> ReadCatalogDeliveryBody(string eventId, CancellationToken ct);

    /// <summary>Reads the retained outbox metadata for the event, with its workflow while publication is pending.</summary>
    ValueTask<OutboxDeliveryRowDto?> ReadRetainedOutbox(string eventId, CancellationToken ct);

    /// <summary>Reads the unfinished Catalog delivery metadata for the event.</summary>
    ValueTask<IReadOnlyList<CatalogDeliveryRowDto>> ReadCatalogDeliveries(string eventId, CancellationToken ct);

    /// <summary>Returns a terminal Catalog delivery to ordinary delivery and saves the tracked changes.</summary>
    ValueTask<bool> ReleaseTerminalCatalogDelivery(string eventId, DateTimeOffset releasedAt, CancellationToken ct);
}
