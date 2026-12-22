using System.Text.Json;
using System.Text.RegularExpressions;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>Reads one album through the public Catalog API and the Public Web page, keeping the raw bodies.</summary>
internal sealed partial class PublicGalleryPages
{
    private readonly Lazy<JsonElement> albumPhoto;
    private readonly Lazy<IReadOnlyList<JsonElement>> imageMetadata;

    private PublicGalleryPages(IReadOnlyList<PublicGalleryResponse> responses, string indexJson, string albumJson, string html)
    {
        Responses = responses;
        Bodies = [indexJson, albumJson, html];
        Html = html;
        albumPhoto = new Lazy<JsonElement>(() =>
        {
            using var album = JsonDocument.Parse(albumJson);
            return album.RootElement.GetProperty("photos").EnumerateArray().Single().Clone();
        });
        imageMetadata = new Lazy<IReadOnlyList<JsonElement>>(() =>
            [.. JsonLdScript().Matches(html)
                .Select(match => JsonElement.Parse(match.Groups["json"].Value))
                .Where(element => element.TryGetProperty("@type", out var type) && type.GetString() == "ImageObject")]);
    }

    /// <summary>Gets what the index, album and page responses said about their status and caching.</summary>
    public IReadOnlyList<PublicGalleryResponse> Responses
    {
        get;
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
    public JsonElement AlbumPhoto => albumPhoto.Value;

    /// <summary>Gets the Schema.org ImageObject metadata rendered on the page; Razor encodes the plus sign of the script type.</summary>
    public IReadOnlyList<JsonElement> ImageMetadata => imageMetadata.Value;

    /// <summary>Gets a value indicating whether the Catalog photo or the page carries a credit.</summary>
    public bool HasCredit =>
        (AlbumPhoto.TryGetProperty("credit", out var credit) && credit.ValueKind != JsonValueKind.Null)
        || Html.Contains("site-photo-credit", StringComparison.Ordinal)
        || ImageMetadata.Count > 0;

    /// <summary>Reads the album in English and keeps what each response said about its status and caching.</summary>
    public static async Task<PublicGalleryPages> Read(HttpClient catalog, HttpClient visitor, string slug, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(visitor);

        using var index = await catalog.GetAsync(new Uri("/api/v1/public/catalog/gallery?culture=en-US", UriKind.Relative), ct);
        using var album = await catalog.GetAsync(new Uri($"/api/v1/public/catalog/gallery/{slug}?culture=en-US", UriKind.Relative), ct);
        using var page = await visitor.GetAsync(new Uri($"/en/gallery/{slug}", UriKind.Relative), ct);
        var responses = new[] { index, album, page }
            .Select(response => new PublicGalleryResponse(response.StatusCode, response.Headers.CacheControl?.NoStore))
            .ToArray();

        return new PublicGalleryPages(
            responses,
            await index.Content.ReadAsStringAsync(ct),
            await album.Content.ReadAsStringAsync(ct),
            await page.Content.ReadAsStringAsync(ct));
    }

    [GeneratedRegex("<script type=\"application/ld(?:\\+|&#x2B;)json\">(?<json>.*?)</script>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex JsonLdScript();
}
