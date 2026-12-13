using System.Net;
using SharedKernel.Branding;

namespace ViajantesTurismo.Public.Web.Branding;

/// <summary>Reads stored Branding logos from Catalog for the public site.</summary>
internal sealed class PublicBrandLogoClient(HttpClient httpClient)
{
    /// <summary>The largest logo that Branding stores; a longer answer is refused.</summary>
    internal const int MaxLogoBytes = 40 * 1024;

    /// <summary>The route of a stored logo, which is the address that the Branding settings carry.</summary>
    internal const string Route = $"/api/v1/{BrandingRoutes.PublicSettingsPath}/logo/{{sha256}}";

    /// <summary>The only media type that Branding stores a logo as.</summary>
    internal const string ContentType = "image/webp";

    private const int HashLength = 64;

    /// <summary>Returns whether the value is a lowercase hexadecimal SHA-256, the only form of a logo address.</summary>
    public static bool IsContentHash(string value) => value.Length == HashLength && value.All(char.IsAsciiHexDigitLower);

    /// <summary>Gets the logo with the given content hash, or null when Catalog has none.</summary>
    /// <exception cref="HttpRequestException">Catalog could not be reached, refused the read or sent a longer answer than a logo.</exception>
    public async Task<byte[]?> Get(string sha256, CancellationToken ct)
    {
        using var response = await httpClient.GetAsync(new Uri(Route.Replace("{sha256}", sha256, StringComparison.Ordinal), UriKind.Relative), ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync(ct);
    }
}
