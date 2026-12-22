using SharedKernel.EventSourcing;
using ViajantesTurismo.Catalog.Application.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

/// <summary>Wraps Catalog tour events in the envelopes the event store hands to projections.</summary>
internal static class CatalogTourEnvelopes
{
    /// <summary>Wraps the event as the revision of a new tour stream, recorded at the position and time.</summary>
    internal static EventEnvelope Of(object data, string eventType, long position, int revision, DateTimeOffset recordedAt) =>
        Of(CatalogTourStreamIds.FromAdminTourId(Guid.CreateVersion7()), data, eventType, position, revision, recordedAt);

    /// <summary>Wraps the event as the revision of the stream, recorded at the position and time.</summary>
    internal static EventEnvelope Of(StreamId streamId, object data, string eventType, long position, int revision, DateTimeOffset recordedAt) =>
        new(streamId, position, StreamRevision.From(revision), Guid.CreateVersion7(), eventType, data, recordedAt);
}
