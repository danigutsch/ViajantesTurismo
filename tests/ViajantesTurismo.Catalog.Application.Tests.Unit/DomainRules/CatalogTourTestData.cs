using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.DomainRules;

/// <summary>Builds tours in a named starting state.</summary>
internal static class CatalogTourTestData
{
    /// <summary>Creates a draft tour that was retired once with the given retirement.</summary>
    /// <param name="adminTourId">The Admin tour the Catalog tour mirrors.</param>
    /// <param name="retirementId">The retirement that retired it.</param>
    public static CatalogTour CreateRetired(Guid adminTourId, Guid retirementId)
    {
        var tour = CatalogTour.CreateDraft(Guid.CreateVersion7(), adminTourId, "andes-2026", "Andes 2026", Guid.CreateVersion7());
        tour.Retire(adminTourId, retirementId);
        return tour;
    }
}
