using SharedKernel.EventSourcing;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.ApplicationRules;

/// <summary>Rejects the first append as a stream revision conflict and passes every later call to another event store.</summary>
internal sealed class ConflictingOnceEventStore(IEventStore inner) : IEventStore
{
    /// <summary>Gets how many appends were attempted, including the rejected one.</summary>
    public int AppendAttempts
    {
        get;
        private set;
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyCollection<EventEnvelope>> Append(
        StreamId streamId,
        ExpectedStreamRevision expectedRevision,
        IReadOnlyCollection<object> events,
        CancellationToken ct)
    {
        RejectFirstAttempt(streamId, expectedRevision);
        return await inner.Append(streamId, expectedRevision, events, ct);
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyCollection<EventEnvelope>> Append(
        StreamId streamId,
        ExpectedStreamRevision expectedRevision,
        IReadOnlyCollection<object> events,
        Guid causationEventId,
        CancellationToken ct)
    {
        RejectFirstAttempt(streamId, expectedRevision);
        return await inner.Append(streamId, expectedRevision, events, causationEventId, ct);
    }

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

    private void RejectFirstAttempt(StreamId streamId, ExpectedStreamRevision expectedRevision)
    {
        AppendAttempts++;
        if (AppendAttempts == 1)
        {
            throw new ExpectedStreamRevisionConflictException(streamId, expectedRevision, null);
        }
    }
}
