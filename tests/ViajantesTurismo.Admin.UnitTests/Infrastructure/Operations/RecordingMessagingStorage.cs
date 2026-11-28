using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Infrastructure.Operations;

namespace ViajantesTurismo.Admin.UnitTests.Infrastructure.Operations;

/// <summary>Serves configured message storage results and records each poison release.</summary>
internal sealed class RecordingMessagingStorage : IMessagingStorage
{
    /// <summary>Gets or sets the stored outbox body.</summary>
    public StoredMessageBody? OutboxBody
    {
        get; set;
    }

    /// <summary>Gets or sets the stored delivery body.</summary>
    public StoredMessageBody? DeliveryBody
    {
        get; set;
    }

    /// <summary>Gets or sets the retained outbox metadata.</summary>
    public OutboxDeliveryRowDto? Outbox
    {
        get; set;
    }

    /// <summary>Gets or sets the unfinished delivery metadata.</summary>
    public IReadOnlyList<CatalogDeliveryRowDto> Deliveries
    {
        get; set;
    } = [];

    /// <summary>Gets or sets whether SharedKernel reports a released message.</summary>
    public bool Releases
    {
        get; set;
    } = true;

    /// <summary>Gets the release requests in order.</summary>
    public List<(string EventId, DateTimeOffset ReleasedAt)> Released
    {
        get;
    } = [];

    /// <summary>Creates a stored body for the given event.</summary>
    public static StoredMessageBody Body(string eventId) => new()
    {
        EventId = eventId,
        EventType = "Tours.Created+V1",
        DataContentType = "application/json",
        PayloadEncoding = "Json",
        Payload = """{"name":"synthetic"}""",
    };

    /// <summary>Creates delivery metadata for the given event.</summary>
    public static CatalogDeliveryRowDto Delivery(string eventId, bool terminal) => new()
    {
        StorageId = Guid.CreateVersion7(),
        EventId = eventId,
        EventType = "Tours.Created+V1",
        RecordedAt = DateTimeOffset.UnixEpoch,
        Attempts = terminal ? 10 : 1,
        LastAttemptAt = DateTimeOffset.UnixEpoch.AddMinutes(1),
        NextAttemptAt = terminal ? null : DateTimeOffset.UnixEpoch.AddMinutes(5),
        TerminalAt = terminal ? DateTimeOffset.UnixEpoch.AddMinutes(1) : null,
    };

    /// <inheritdoc />
    public ValueTask<StoredMessageBody?> ReadOutboxBody(string eventId, CancellationToken ct) => ValueTask.FromResult(OutboxBody);

    /// <inheritdoc />
    public ValueTask<StoredMessageBody?> ReadCatalogDeliveryBody(string eventId, CancellationToken ct) => ValueTask.FromResult(DeliveryBody);

    /// <inheritdoc />
    public ValueTask<OutboxDeliveryRowDto?> ReadRetainedOutbox(string eventId, CancellationToken ct) => ValueTask.FromResult(Outbox);

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<CatalogDeliveryRowDto>> ReadCatalogDeliveries(string eventId, CancellationToken ct) =>
        ValueTask.FromResult(Deliveries);

    /// <inheritdoc />
    public ValueTask<bool> ReleaseTerminalCatalogDelivery(string eventId, DateTimeOffset releasedAt, CancellationToken ct)
    {
        Released.Add((eventId, releasedAt));
        return ValueTask.FromResult(Releases);
    }
}
