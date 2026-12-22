namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>
/// A Catalog host with one published gallery photo that has no credit yet, and an Admin client for the Catalog management API.
/// Every client the scenario hands out is disposed with it.
/// </summary>
internal sealed class PhotoCreditScenario : IAsyncDisposable
{
    private readonly PublicCatalogProxyTestScope scope;

    private PhotoCreditScenario(PublicCatalogProxyTestScope scope, Guid imageId)
    {
        this.scope = scope;
        ImageId = imageId;
        Admin = scope.CreateCatalogCaller("Admin");
    }

    /// <summary>The photo that has no credit yet, or an identifier no store knows when the scenario has no photo.</summary>
    public Guid ImageId
    {
        get;
    }

    /// <summary>A client signed in as the sole Admin.</summary>
    public HttpClient Admin
    {
        get;
    }

    /// <summary>The photo credits and audit records saved through the Catalog API.</summary>
    public TestPhotoCreditStore Credits => scope.PhotoCredits;

    /// <summary>Starts with one published gallery photo, captioned <c>Caption</c>, in an album with the slug.</summary>
    public static async Task<PhotoCreditScenario> UnrecordedPhoto(string slug, CancellationToken ct)
    {
        var scope = new PublicCatalogProxyTestScope();
        var imageId = await scope.SeedCreditedGalleryPhoto(slug, "Caption", ct);
        return new PhotoCreditScenario(scope, imageId);
    }

    /// <summary>Starts with no photo; <see cref="ImageId"/> names an image that no store knows.</summary>
    public static PhotoCreditScenario WithoutPhoto() => new(new PublicCatalogProxyTestScope(), Guid.CreateVersion7());

    /// <summary>Creates a client signed in with the role.</summary>
    public HttpClient ClientAs(string role) => scope.CreateCatalogCaller(role);

    /// <summary>Creates a client that sends no credentials.</summary>
    public HttpClient Anonymous() => scope.CreateDirectCatalogCaller(IPAddress.Loopback);

    /// <inheritdoc />
    public async ValueTask DisposeAsync() => await scope.DisposeAsync();
}
