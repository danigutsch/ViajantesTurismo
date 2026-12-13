using SharedKernel.EventSourcing;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.ApplicationRules;

/// <summary>An event store whose streams cannot be read.</summary>
internal sealed class FailingLoadEventStore : IEventStore
{
    /// <inheritdoc />
    public ValueTask<IReadOnlyCollection<EventEnvelope>> Append(
        StreamId streamId,
        ExpectedStreamRevision expectedRevision,
        IReadOnlyCollection<object> events,
        CancellationToken ct) => throw new NotSupportedException("This event store only fails reads.");

    /// <inheritdoc />
    public ValueTask<IReadOnlyCollection<EventEnvelope>> Append(
        StreamId streamId,
        ExpectedStreamRevision expectedRevision,
        IReadOnlyCollection<object> events,
        Guid causationEventId,
        CancellationToken ct) => throw new NotSupportedException("This event store only fails reads.");

    /// <inheritdoc />
    public ValueTask<IReadOnlyCollection<EventEnvelope>> Load(
        StreamId streamId,
        StreamRevision? afterRevision,
        CancellationToken ct) => throw new IOException("Simulated stream read failure.");

    /// <inheritdoc />
    public ValueTask<IReadOnlyCollection<EventEnvelope>> LoadAfter(
        long position,
        int maxCount,
        CancellationToken ct) => throw new IOException("Simulated stream read failure.");
}
