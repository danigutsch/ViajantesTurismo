using ViajantesTurismo.Catalog.Application.IntegrationEvents;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Supplies fixed inbox readings and records the duplicate filters the endpoint asked for.</summary>
internal sealed class StubCatalogInboxOperationsQuery(GetCatalogInboxHealthDto health, GetCatalogInboxDuplicatePageDto page)
    : ICatalogInboxOperationsQuery
{
    /// <summary>Gets the filters of the last duplicate page read, or null when none was read.</summary>
    public CatalogInboxDuplicateFilters? Filters
    {
        get;
        private set;
    }

    /// <inheritdoc />
    public Task<GetCatalogInboxHealthDto> ReadHealth(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(health);
    }

    /// <inheritdoc />
    public Task<GetCatalogInboxDuplicatePageDto> ReadPage(CatalogInboxDuplicateFilters filters, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Filters = filters;
        return Task.FromResult(page);
    }
}
