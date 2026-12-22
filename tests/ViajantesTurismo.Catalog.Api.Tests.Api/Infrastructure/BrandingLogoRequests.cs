using System.Net.Http.Headers;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>Sends Branding logo upload and read requests in tests.</summary>
internal static class BrandingLogoRequests
{
    /// <summary>The largest upload the Branding logo endpoint accepts.</summary>
    internal const int MaxUploadBytes = 1024 * 1024;

    /// <summary>The versioned management upload and delete route.</summary>
    internal const string ManagementLogoPath = $"/api/v1/{BrandingRoutes.ManagementSettingsPath}/logo";
    private const string PublicLogoPathPrefix = $"/api/v1/{BrandingRoutes.PublicSettingsPath}/logo/";

    /// <summary>Sends a PUT of raw image bytes with the declared content type and optional If-Match values.</summary>
    public static async Task<HttpResponseMessage> PutLogo(HttpClient client, byte[] content, string contentType, params string[] ifMatch)
    {
        ArgumentNullException.ThrowIfNull(client);

        using var message = new HttpRequestMessage(HttpMethod.Put, new Uri(ManagementLogoPath, UriKind.Relative))
        {
            Content = new ByteArrayContent(content)
        };
        message.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        if (ifMatch.Length > 0)
        {
            if (!message.Headers.TryAddWithoutValidation("If-Match", ifMatch))
            {
                throw new InvalidOperationException("The request could not carry the If-Match header.");
            }
        }

        return await client.SendAsync(message, TestContext.Current.CancellationToken);
    }

    /// <summary>Sends a DELETE of the logo, adding an If-Match header when values are given.</summary>
    public static async Task<HttpResponseMessage> DeleteLogo(HttpClient client, params string[] ifMatch)
    {
        ArgumentNullException.ThrowIfNull(client);

        using var message = new HttpRequestMessage(HttpMethod.Delete, new Uri(ManagementLogoPath, UriKind.Relative));
        if (ifMatch.Length > 0)
        {
            if (!message.Headers.TryAddWithoutValidation("If-Match", ifMatch))
            {
                throw new InvalidOperationException("The request could not carry the If-Match header.");
            }
        }

        return await client.SendAsync(message, TestContext.Current.CancellationToken);
    }

    /// <summary>Sends a GET of the public logo with the given address and optional If-None-Match value.</summary>
    public static async Task<HttpResponseMessage> GetLogo(HttpClient client, string address, string? ifNoneMatch = null)
    {
        ArgumentNullException.ThrowIfNull(client);

        using var message = new HttpRequestMessage(HttpMethod.Get, new Uri(PublicLogoPathPrefix + address, UriKind.Relative));
        if (ifNoneMatch is not null)
        {
            if (!message.Headers.TryAddWithoutValidation("If-None-Match", ifNoneMatch))
            {
                throw new InvalidOperationException("The request could not carry the If-None-Match header.");
            }
        }

        return await client.SendAsync(message, TestContext.Current.CancellationToken);
    }
}
