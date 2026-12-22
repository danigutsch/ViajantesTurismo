using ViajantesTurismo.Catalog.Api;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Application.Tests.Scenarios;

/// <summary>A Catalog API over in-memory stores, with the requests the workflow steps send to it.</summary>
public sealed class CatalogApiScenario : IDisposable
{
    private readonly TestCatalogTourReadModelStore tourStore = new();
    private readonly TestPublicContentStore publicContentStore = new();
    private WebApplicationFactory<CatalogApiMarker>? factory;
    private HttpClient? client;

    /// <summary>Gets the id of the catalog tour the scenario is about.</summary>
    public Guid CatalogTourId { get; private set; } = Guid.CreateVersion7();

    private HttpClient Client
    {
        get
        {
            if (client is null)
            {
                factory = CatalogApiTestHost.Create(tourStore, publicContentStore);
                client = factory.CreateClient();
            }

            return client;
        }
    }

    /// <summary>Starting state: an unpublished draft at version 1 exists for <paramref name="identifier"/>.</summary>
    public async Task HaveDraft(string identifier)
    {
        CatalogTourId = Guid.CreateVersion7();
        await tourStore.UpsertDraft(
            new CatalogTourDraftReadModel(
                CatalogTourId,
                Guid.CreateVersion7(),
                identifier,
                $"{identifier} draft",
                identifier,
                false,
                1,
                new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Starting state: the scenario is about a tour that has no draft.</summary>
    public void HaveNoDraft() => CatalogTourId = Guid.CreateVersion7();

    /// <summary>Saves the presentation over version 1.</summary>
    public async Task<HttpResponseMessage> SavePresentation(string title, string slug) =>
        await Client.PutAsJsonAsync(
            new Uri($"/api/v1/catalog/tours/{CatalogTourId}/presentation", UriKind.Relative),
            new UpsertCatalogTourPresentationRequest
            {
                Title = title,
                Slug = slug,
                Summary = $"Summary for {title}",
                ExpectedVersion = 1
            },
            TestContext.Current.CancellationToken);

    /// <summary>Publishes the tour over <paramref name="expectedVersion"/>.</summary>
    public async Task<HttpResponseMessage> Publish(long expectedVersion) =>
        await Client.PostAsJsonAsync(
            new Uri($"/api/v1/catalog/tours/{CatalogTourId}/publish", UriKind.Relative),
            new CatalogTourPublicationRequest { ExpectedVersion = expectedVersion },
            TestContext.Current.CancellationToken);

    /// <summary>Saves localized public content under <paramref name="key"/>.</summary>
    public async Task<HttpResponseMessage> SavePublicContent(string key, UpsertPublicContentRequest request) =>
        await Client.PutAsJsonAsync(
            new Uri($"/api/v1/catalog/public-content/{key}", UriKind.Relative),
            request,
            TestContext.Current.CancellationToken);

    /// <summary>Reads an API resource by its relative path.</summary>
    public async Task<HttpResponseMessage> Get(string path) =>
        await Client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

    /// <inheritdoc />
    public void Dispose()
    {
        client?.Dispose();
        factory?.Dispose();
    }
}
