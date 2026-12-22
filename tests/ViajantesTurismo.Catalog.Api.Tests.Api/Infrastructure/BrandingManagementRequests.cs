namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>Sends Branding management settings requests in tests.</summary>
internal static class BrandingManagementRequests
{
    private const string ManagementSettingsPath = $"/api/v1/{BrandingRoutes.ManagementSettingsPath}";

    /// <summary>Sends a PUT of the settings, adding an If-Match header when values are given.</summary>
    public static async Task<HttpResponseMessage> PutSettings(HttpClient client, BrandingSettingsDto request, params string[] ifMatch)
    {
        ArgumentNullException.ThrowIfNull(client);

        using var message = new HttpRequestMessage(HttpMethod.Put, new Uri(ManagementSettingsPath, UriKind.Relative))
        {
            Content = JsonContent.Create(request)
        };
        if (ifMatch.Length > 0)
        {
            if (!message.Headers.TryAddWithoutValidation("If-Match", ifMatch))
            {
                throw new InvalidOperationException("The request could not carry the If-Match header.");
            }
        }

        return await client.SendAsync(message, TestContext.Current.CancellationToken);
    }

    /// <summary>Sends a GET for the management settings.</summary>
    public static async Task<HttpResponseMessage> GetSettings(HttpClient client)
    {
        ArgumentNullException.ThrowIfNull(client);

        return await client.GetAsync(new Uri(ManagementSettingsPath, UriKind.Relative), TestContext.Current.CancellationToken);
    }
}
