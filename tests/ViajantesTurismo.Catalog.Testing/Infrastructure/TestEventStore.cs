using SharedKernel.EventSourcing;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.Testing.Infrastructure;

/// <summary>Thread-safe in-memory event store with global positions, optimistic stream revision checks and one tour per slug.</summary>
internal sealed class TestEventStore : IEventStore
{
    private readonly Lock gate = new();
    private readonly Dictionary<StreamId, List<EventEnvelope>> streams = [];
    private long position;

    /// <summary>Appends events to the stream after checking the expected revision; throws ExpectedStreamRevisionConflictException on mismatch.</summary>
    public async ValueTask<IReadOnlyCollection<EventEnvelope>> Append(
        StreamId streamId,
        ExpectedStreamRevision expectedRevision,
        IReadOnlyCollection<object> events,
        CancellationToken ct) => await AppendEvents(streamId, expectedRevision, events, causationEventId: null, ct);

    /// <inheritdoc />
    public async ValueTask<IReadOnlyCollection<EventEnvelope>> Append(
        StreamId streamId,
        ExpectedStreamRevision expectedRevision,
        IReadOnlyCollection<object> events,
        Guid causationEventId,
        CancellationToken ct)
    {
        if (causationEventId == Guid.Empty)
        {
            throw new ArgumentException("The causation event identifier must be nonempty.", nameof(causationEventId));
        }

        return await AppendEvents(streamId, expectedRevision, events, causationEventId, ct);
    }

    private ValueTask<IReadOnlyCollection<EventEnvelope>> AppendEvents(
        StreamId streamId,
        ExpectedStreamRevision expectedRevision,
        IReadOnlyCollection<object> events,
        Guid? causationEventId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(events);
        ct.ThrowIfCancellationRequested();

        lock (gate)
        {
            return ValueTask.FromResult<IReadOnlyCollection<EventEnvelope>>(AppendCore(streamId, expectedRevision, events, causationEventId));
        }
    }

    /// <summary>Loads the stream's events after the given revision, or all of them when null; empty when the stream does not exist.</summary>
    public ValueTask<IReadOnlyCollection<EventEnvelope>> Load(
        StreamId streamId,
        StreamRevision? afterRevision,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        lock (gate)
        {
            if (!streams.TryGetValue(streamId, out var stream))
            {
                return ValueTask.FromResult<IReadOnlyCollection<EventEnvelope>>([]);
            }

            var events = stream
                .Where(envelope => afterRevision is null || envelope.Revision.Value > afterRevision.Value.Value)
                .ToArray();
            return ValueTask.FromResult<IReadOnlyCollection<EventEnvelope>>(events);
        }
    }

    /// <summary>Loads up to the given count of events across all streams with a position greater than the given one, ordered by position.</summary>
    public ValueTask<IReadOnlyCollection<EventEnvelope>> LoadAfter(
        long position,
        int maxCount,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        lock (gate)
        {
            var events = streams.Values
                .SelectMany(static stream => stream)
                .Where(envelope => envelope.Position > position)
                .OrderBy(envelope => envelope.Position)
                .Take(maxCount)
                .ToArray();
            return ValueTask.FromResult<IReadOnlyCollection<EventEnvelope>>(events);
        }
    }

    /// <summary>Seeds the stream for a tour read model with created, and for published tours presentation-changed and published, events.</summary>
    public void SeedTour(CatalogTourDraftReadModel tour)
    {
        ArgumentNullException.ThrowIfNull(tour);

        var streamId = CatalogTourStreamIds.FromAdminTourId(tour.AdminTourId);
        var initialSlug = CatalogTourSlug.IsCanonical(tour.Slug)
            ? tour.Slug
            : CatalogTourSlug.CreateInitial(tour.Identifier, tour.CatalogTourId);
        lock (gate)
        {
            _ = AppendCore(
                streamId,
                ExpectedStreamRevision.NoStream,
                [new CatalogTourDraftCreated(
                    tour.CatalogTourId,
                    tour.AdminTourId,
                    tour.Identifier,
                    tour.Title,
                    Guid.CreateVersion7(),
                    initialSlug)]);
            if (tour.IsPublished)
            {
                _ = AppendCore(
                    streamId,
                    ExpectedStreamRevision.From(StreamRevision.From(1)),
                    [new CatalogTourPresentationChanged(
                        tour.CatalogTourId,
                        tour.Title,
                        tour.Slug,
                        tour.Summary,
                        tour.Description,
                        tour.Itinerary,
                        tour.SeoTitle,
                        tour.SeoDescription)]);
                _ = AppendCore(
                    streamId,
                    ExpectedStreamRevision.From(StreamRevision.From(2)),
                    [new CatalogTourPublished(tour.CatalogTourId)]);
            }
        }
    }

    private List<EventEnvelope> AppendCore(
        StreamId streamId,
        ExpectedStreamRevision expectedRevision,
        IReadOnlyCollection<object> events,
        Guid? causationEventId = null)
    {
        var stream = GetOrCreateStream(streamId);
        EnsureExpectedRevision(streamId, stream.Count, expectedRevision);
        EnsureSlugIsAvailable(streamId, events);

        var appended = new List<EventEnvelope>(events.Count);
        foreach (var domainEvent in events)
        {
            ArgumentNullException.ThrowIfNull(domainEvent);
            var revision = StreamRevision.From(stream.Count + 1L);
            var envelope = new EventEnvelope(
                streamId,
                ++position,
                revision,
                Guid.CreateVersion7(),
                domainEvent.GetType().FullName ?? domainEvent.GetType().Name,
                domainEvent,
                TimeProvider.System.GetUtcNow())
            {
                CausationEventId = causationEventId,
            };
            stream.Add(envelope);
            appended.Add(envelope);
        }

        return appended;
    }

    private List<EventEnvelope> GetOrCreateStream(StreamId streamId)
    {
        if (!streams.TryGetValue(streamId, out var stream))
        {
            stream = [];
            streams.Add(streamId, stream);
        }

        return stream;
    }

    private void EnsureSlugIsAvailable(StreamId streamId, IReadOnlyCollection<object> events)
    {
        var slug = events.Select(GetSlug).LastOrDefault(static slug => slug is not null);
        var isTaken = slug is not null && streams.Any(entry => entry.Key != streamId
            && entry.Value.Select(static envelope => GetSlug(envelope.Data)).LastOrDefault(static current => current is not null) == slug);
        if (isTaken)
        {
            throw new CatalogTourSlugConflictException();
        }
    }

    private static string? GetSlug(object domainEvent) => domainEvent switch
    {
        CatalogTourDraftCreated created => created.InitialSlug,
        CatalogTourPresentationChanged changed => changed.Slug,
        _ => null
    };

    private static void EnsureExpectedRevision(
        StreamId streamId,
        int currentRevision,
        ExpectedStreamRevision expectedRevision)
    {
        if ((!expectedRevision.RequiresEmptyStream && expectedRevision.Value is null)
            || (expectedRevision.RequiresEmptyStream && currentRevision == 0)
            || expectedRevision.Value == currentRevision)
        {
            return;
        }

        throw new ExpectedStreamRevisionConflictException(
            streamId,
            expectedRevision,
            currentRevision == 0 ? null : StreamRevision.From(currentRevision));
    }
}
