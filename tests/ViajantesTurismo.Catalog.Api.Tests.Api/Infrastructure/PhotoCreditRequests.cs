using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>Sends the administrator photo credit requests of the Catalog management API.</summary>
internal static class PhotoCreditRequests
{
    /// <summary>Gets reviewed credit fields for a photo whose original title differs from its localized label.</summary>
    public static CatalogPhotoCreditDto Credit(string creatorName = "Ana Silva", string? workTitle = "Por do sol na Serra") => new()
    {
        CreatorName = creatorName,
        CreatorKind = CatalogPhotoCreditCreatorKind.Person,
        WorkTitle = workTitle,
        SourceUrl = new Uri("https://archive.example.org/photos/serra"),
        License = CatalogPhotoCreditLicense.CcBy,
        LicenseTermsUrl = new Uri("https://creativecommons.org/licenses/by/4.0/"),
    };

    /// <summary>Gets the address of an image's credit, or of one of its review transitions.</summary>
    public static Uri Address(Guid imageId, string? transition = null) =>
        new($"/api/v1/catalog/media/images/{imageId:D}/credit{(transition is null ? string.Empty : "/" + transition)}", UriKind.Relative);

    /// <summary>Records an image's credit, or revises the version that <paramref name="ifMatch"/> names.</summary>
    public static async Task<HttpResponseMessage> Record(
        HttpClient client, Guid imageId, CatalogPhotoCreditDto credit, string? ifMatch, CancellationToken ct) =>
        await client.PutIfMatch(Address(imageId), credit, ifMatch, ct);

    /// <summary>Requests an approve, publish or withdraw transition of the version that <paramref name="ifMatch"/> names.</summary>
    public static async Task<HttpResponseMessage> Transition(
        HttpClient client, Guid imageId, string transition, string? ifMatch, CancellationToken ct) =>
        await client.PostIfMatch(Address(imageId, transition), ifMatch, ct);

    /// <summary>Records, approves and publishes a credit, failing when a step does not succeed.</summary>
    public static async Task Publish(HttpClient client, Guid imageId, CatalogPhotoCreditDto credit, CancellationToken ct)
    {
        using var recorded = await Record(client, imageId, credit, ifMatch: null, ct);
        recorded.EnsureSuccessStatusCode();
        using var approved = await Transition(client, imageId, "approve", "\"1\"", ct);
        approved.EnsureSuccessStatusCode();
        using var published = await Transition(client, imageId, "publish", "\"2\"", ct);
        published.EnsureSuccessStatusCode();
    }
}
