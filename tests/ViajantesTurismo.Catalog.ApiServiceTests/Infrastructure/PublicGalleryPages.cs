using System.Text.Json;
using System.Text.RegularExpressions;

namespace ViajantesTurismo.Catalog.ApiServiceTests.Infrastructure;

/// <summary>Reads one album through the public Catalog API and the Public Web page, keeping the raw bodies.</summary>
internal sealed partial class PublicGalleryPages
{
    private PublicGalleryPages(string indexJson, string albumJson, string html)
    {
        Bodies = [indexJson, albumJson, html];
        Html = html;
        using var album = JsonDocument.Parse(albumJson);
        AlbumPhoto = album.RootElement.GetProperty("photos").EnumerateArray().Single().Clone();
        ImageMetadata = [.. JsonLdScript().Matches(html)
            .Select(match => JsonElement.Parse(match.Groups["json"].Value))
            .Where(element => element.TryGetProperty("@type", out var type) && type.GetString() == "ImageObject")];
    }

    /// <summary>Gets the index JSON, album JSON and page HTML.</summary>
    public IReadOnlyList<string> Bodies
    {
        get;
    }

    /// <summary>Gets the rendered album page.</summary>
    public string Html
    {
        get;
    }

    /// <summary>Gets the album's only photo as served by the Catalog API.</summary>
    public JsonElement AlbumPhoto
    {
        get;
    }

    /// <summary>Gets the Schema.org ImageObject metadata rendered on the page; Razor encodes the plus sign of the script type.</summary>
    public IReadOnlyList<JsonElement> ImageMetadata
    {
        get;
    }

    /// <summary>Gets a value indicating whether the Catalog photo or the page carries a credit.</summary>
    public bool HasCredit =>
        (AlbumPhoto.TryGetProperty("credit", out var credit) && credit.ValueKind != JsonValueKind.Null)
        || Html.Contains("site-photo-credit", StringComparison.Ordinal)
        || ImageMetadata.Count > 0;

    /// <summary>Reads the album in English, checking that every response succeeds without caching.</summary>
    public static async Task<PublicGalleryPages> Read(HttpClient catalog, HttpClient visitor, string slug, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(visitor);

        using var index = await catalog.GetAsync(new Uri("/api/v1/public/catalog/gallery?culture=en-US", UriKind.Relative), ct);
        using var album = await catalog.GetAsync(new Uri($"/api/v1/public/catalog/gallery/{slug}?culture=en-US", UriKind.Relative), ct);
        using var page = await visitor.GetAsync(new Uri($"/en/gallery/{slug}", UriKind.Relative), ct);
        foreach (var response in new[] { index, album, page })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        }

        return new PublicGalleryPages(
            await index.Content.ReadAsStringAsync(ct),
            await album.Content.ReadAsStringAsync(ct),
            await page.Content.ReadAsStringAsync(ct));
    }

    [GeneratedRegex("<script type=\"application/ld(?:\\+|&#x2B;)json\">(?<json>.*?)</script>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex JsonLdScript();
}
