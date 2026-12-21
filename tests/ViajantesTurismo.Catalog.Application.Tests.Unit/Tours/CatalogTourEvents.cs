using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

/// <summary>Creates Catalog tour events for the tour <c>andes-2026</c>.</summary>
internal static class CatalogTourEvents
{
    /// <summary>Creates the event that records a new draft of the tour with its initial slug.</summary>
    internal static CatalogTourDraftCreated DraftCreated() =>
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), "andes-2026", "Andes 2026", Guid.CreateVersion7(), "andes-2026");
}
