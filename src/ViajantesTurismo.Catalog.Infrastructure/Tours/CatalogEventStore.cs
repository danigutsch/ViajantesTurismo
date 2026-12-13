using Npgsql;
using SharedKernel.EventSourcing;
using SharedKernel.EventSourcing.Npgsql;
using ViajantesTurismo.Catalog.Application.Tours;

namespace ViajantesTurismo.Catalog.Infrastructure.Tours;

/// <summary>Stores Catalog events in PostgreSQL and reports an append that takes the address of another tour.</summary>
/// <param name="inner">The PostgreSQL event store.</param>
internal sealed class CatalogEventStore(PostgreSqlEventStore inner) : IEventStore
{
    /// <inheritdoc />
    public async ValueTask<IReadOnlyCollection<EventEnvelope>> Append(
        StreamId streamId,
        ExpectedStreamRevision expectedRevision,
        IReadOnlyCollection<object> events,
        CancellationToken ct)
    {
        try
        {
            return await inner.Append(streamId, expectedRevision, events, ct).ConfigureAwait(false);
        }
        catch (PostgresException exception) when (IsSlugTaken(exception))
        {
            throw new CatalogTourSlugConflictException(CatalogTourSlugConflictException.DefaultMessage, exception);
        }
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyCollection<EventEnvelope>> Append(
        StreamId streamId,
        ExpectedStreamRevision expectedRevision,
        IReadOnlyCollection<object> events,
        Guid causationEventId,
        CancellationToken ct)
    {
        try
        {
            return await inner.Append(streamId, expectedRevision, events, causationEventId, ct).ConfigureAwait(false);
        }
        catch (PostgresException exception) when (IsSlugTaken(exception))
        {
            throw new CatalogTourSlugConflictException(CatalogTourSlugConflictException.DefaultMessage, exception);
        }
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyCollection<EventEnvelope>> Load(
        StreamId streamId, StreamRevision? afterRevision, CancellationToken ct) =>
        await inner.Load(streamId, afterRevision, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async ValueTask<IReadOnlyCollection<EventEnvelope>> LoadAfter(long position, int maxCount, CancellationToken ct) =>
        await inner.LoadAfter(position, maxCount, ct).ConfigureAwait(false);

    private static bool IsSlugTaken(PostgresException exception) =>
        exception.SqlState == PostgresErrorCodes.UniqueViolation
        && string.Equals(exception.ConstraintName, CatalogTourStreamEntityConfiguration.SlugIndexName, StringComparison.Ordinal);
}
