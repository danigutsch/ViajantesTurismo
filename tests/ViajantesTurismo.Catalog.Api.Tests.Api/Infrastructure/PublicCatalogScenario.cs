using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.PublicContent;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>A Catalog host over empty tour and public content stores, read by visitors who carry no credentials.</summary>
internal sealed class PublicCatalogScenario : IAsyncDisposable
{
    private WebApplicationFactory<CatalogApiMarker>? factory;
    private readonly List<HttpClient> clients = [];

    private PublicCatalogScenario()
    {
    }

    /// <summary>The tour store the host reads.</summary>
    public TestCatalogTourReadModelStore Tours
    {
        get;
    } = new();

    /// <summary>The public content store the host reads.</summary>
    public TestPublicContentStore Content
    {
        get;
    } = new();

    /// <summary>Starts with no tours and no content.</summary>
    public static PublicCatalogScenario Empty() => new();

    /// <summary>Stores a published tour with a summary and stream version 3.</summary>
    public async Task<CatalogTourDraftReadModel> PublishTour(string title, string slug)
    {
        var tour = CatalogApiCachingTestData.CreatePublishedTour(Guid.CreateVersion7(), title, slug);
        await Tours.UpsertDraft(tour, TestContext.Current.CancellationToken);
        return tour;
    }

    /// <summary>Stores published <c>home.hero</c> content whose English and Portuguese variants carry the title.</summary>
    public async Task<EditablePublicContent> PublishContent(string title)
    {
        var content = CatalogApiCachingTestData.CreatePublishedContent(title);
        await Content.AddContent(content, TestContext.Current.CancellationToken);
        return content;
    }

    /// <summary>Creates a client without credentials, starting the host on first use.</summary>
    public HttpClient CreateAnonymousClient()
    {
        factory ??= CatalogApiTestHost.Create(Tours, Content);
        var client = factory.CreateClient();
        clients.Add(client);
        client.DefaultRequestHeaders.Authorization = null;
        return client;
    }

    /// <summary>Disposes the clients it created and the host when it was started.</summary>
    public async ValueTask DisposeAsync()
    {
        foreach (var client in clients)
        {
            client.Dispose();
        }

        if (factory is not null)
        {
            await factory.DisposeAsync();
        }
    }
}
