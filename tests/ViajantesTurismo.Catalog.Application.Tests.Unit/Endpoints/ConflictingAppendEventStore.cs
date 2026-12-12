using SharedKernel.EventSourcing;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Reads from another event store and rejects every append as a stream revision conflict.</summary>
internal sealed class ConflictingAppendEventStore(IEventStore inner) : IEventStore
{
    /// <inheritdoc />
    public ValueTask<IReadOnlyCollection<EventEnvelope>> Append(
        StreamId streamId,
        ExpectedStreamRevision expectedRevision,
        IReadOnlyCollection<object> events,
        CancellationToken ct) => throw new ExpectedStreamRevisionConflictException(streamId, expectedRevision, null);

    /// <inheritdoc />
    public ValueTask<IReadOnlyCollection<EventEnvelope>> Append(
        StreamId streamId,
        ExpectedStreamRevision expectedRevision,
        IReadOnlyCollection<object> events,
        Guid causationEventId,
        CancellationToken ct) => throw new ExpectedStreamRevisionConflictException(streamId, expectedRevision, null);

    /// <inheritdoc />
    public async ValueTask<IReadOnlyCollection<EventEnvelope>> Load(
        StreamId streamId,
        StreamRevision? afterRevision,
        CancellationToken ct) => await inner.Load(streamId, afterRevision, ct);

    /// <inheritdoc />
    public async ValueTask<IReadOnlyCollection<EventEnvelope>> LoadAfter(
        long position,
        int maxCount,
        CancellationToken ct) => await inner.LoadAfter(position, maxCount, ct);
}
