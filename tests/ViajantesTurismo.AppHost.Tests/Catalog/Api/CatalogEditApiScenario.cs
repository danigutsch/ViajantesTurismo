using System.Net;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Infrastructure;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Api;

/// <summary>Runs the composed Catalog API on a migrated PostgreSQL database and sends the edits of two administrators.</summary>
internal sealed class CatalogEditApiScenario(string connectionString, HttpClient client, IAsyncDisposable host) : IAsyncDisposable
{
    private static readonly Uri Content = new("/api/v1/catalog/public-content/home.hero", UriKind.Relative);

    /// <summary>Migrates the database and starts the API with an administrator client.</summary>
    /// <param name="connectionString">The disposable database.</param>
    /// <param name="ct">Cancels the start.</param>
    public static async Task<CatalogEditApiScenario> Start(string connectionString, CancellationToken ct)
    {
        await using var database = Open(connectionString);
        await database.Database.MigrateAsync(ct);
        var (client, host) = CatalogApiTestHost.CreateProductionClient(
            builder => builder.ConfigureTestServices(services => services.Replace(ServiceDescriptor.Scoped(_ => Open(connectionString)))),
            "Admin");
        return new CatalogEditApiScenario(connectionString, client, host);
    }

    /// <summary>Creates the values of one content entry.</summary>
    /// <param name="id">The identifier of the entry.</param>
    /// <param name="title">The title in both languages.</param>
    public static UpsertPublicContentRequest ContentOf(Guid id, string title)
    {
        var request = new UpsertPublicContentRequest { Id = id, SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates };
        foreach (var language in PublicContentLanguageTags.All)
        {
            request.Variants.Add(new PublicContentVariantDto { Language = language, Title = title, Body = "Ride with us" });
        }

        return request;
    }

    /// <summary>Saves the content entry.</summary>
    public async Task<HttpResponseMessage> SaveContent(UpsertPublicContentRequest request, string? ifMatch, CancellationToken ct) =>
        await client.PutIfMatch(Content, request, ifMatch, ct);

    /// <summary>Reads the title that the stored content entry has in both languages, and its entity tag.</summary>
    public async Task<(string Title, string? EntityTag)> ReadContent(CancellationToken ct)
    {
        using var response = await client.GetAsync(Content, ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var entry = await response.Content.ReadFromJsonAsync<PublicContentDto>(ct);
        return (string.Join(", ", entry.ShouldNotBeNull().Variants.Select(variant => variant.Title).Distinct()), response.Headers.ETag?.ToString());
    }

    /// <summary>Stores a photo whose description waits for a review, and returns its identifier.</summary>
    public async Task<Guid> SeedPendingImage(CancellationToken ct)
    {
        var image = PublicMediaImageTestFactory.CreateReadyImage(Guid.CreateVersion7(), "one.jpg", "one-640.jpg", "sha256:one", "One", 0, isCover: true);
        await using var database = Open(connectionString);
        var stored = database.PublicMediaImages.Add(image);
        stored.Property(added => added.Version).CurrentValue = 1;
        await database.SaveChangesAsync(ct);
        return image.Id;
    }

    /// <summary>Approves a description of the photo.</summary>
    public async Task<HttpResponseMessage> Review(Guid imageId, string altText, string? ifMatch, CancellationToken ct) =>
        await client.PutIfMatch(
            new Uri($"/api/v1/catalog/media/images/{imageId}/accessibility-review", UriKind.Relative),
            new PublicMediaImageAccessibilityReviewRequest { Language = PublicContentLanguageTags.EnglishUnitedStates, AltText = altText },
            ifMatch,
            ct);

    /// <summary>Reads the description of the stored photo and its entity tag.</summary>
    public async Task<(string AltText, string? EntityTag)> ReadImage(Guid imageId, CancellationToken ct)
    {
        using var response = await client.GetAsync(new Uri($"/api/v1/catalog/media/images/{imageId}", UriKind.Relative), ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var image = await response.Content.ReadFromJsonAsync<CatalogMediaImageDto>(ct);
        return (image.ShouldNotBeNull().AltText, response.Headers.ETag?.ToString());
    }

    /// <summary>Records a credit of the photo.</summary>
    public async Task<HttpResponseMessage> RecordCredit(Guid imageId, string creatorName, string? ifMatch, CancellationToken ct) =>
        await client.PutIfMatch(CreditOf(imageId), new CatalogPhotoCreditDto { CreatorName = creatorName }, ifMatch, ct);

    /// <summary>Approves, publishes or withdraws the credit of the photo.</summary>
    public async Task<HttpResponseMessage> ChangeCredit(Guid imageId, string step, string? ifMatch, CancellationToken ct) =>
        await client.PostIfMatch(CreditOf(imageId, "/" + step), ifMatch, ct);

    /// <summary>Reads the stored credit of the photo and its entity tag.</summary>
    public async Task<(CatalogPhotoCreditReviewDto Review, string? EntityTag)> ReadCredit(Guid imageId, CancellationToken ct)
    {
        using var response = await client.GetAsync(CreditOf(imageId), ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var review = await response.Content.ReadFromJsonAsync<CatalogPhotoCreditReviewDto>(ct);
        return (review.ShouldNotBeNull(), response.Headers.ETag?.ToString());
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        await host.DisposeAsync();
    }

    private static Uri CreditOf(Guid imageId, string step = "") => new($"/api/v1/catalog/media/images/{imageId}/credit{step}", UriKind.Relative);

    private static CatalogDbContext Open(string connectionString)
    {
        var database = new CatalogDbContextDesignTimeFactory().CreateDbContext([]);
        database.Database.SetConnectionString(connectionString);
        return database;
    }
}
