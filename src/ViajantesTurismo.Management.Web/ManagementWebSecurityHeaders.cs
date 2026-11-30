using Microsoft.AspNetCore.Components.Endpoints;
using SharedKernel.AspNetCore;
using SharedKernel.HttpCaching.AspNetCore;

namespace ViajantesTurismo.Management.Web;

/// <summary>
/// Applies the Management Web security headers and content security policy.
/// </summary>
internal static class ManagementWebSecurityHeaders
{
    /// <summary>
    /// The policy of every response except a document artifact download. Images come from the site, from <c>data:</c> URIs in
    /// the site stylesheets, and from the flag folder of the stylesheet pinned in <c>App.razor</c>; an architecture test keeps
    /// that folder in step with the stylesheet address. Connections stay on the site: <c>'self'</c> covers the WebSocket of
    /// the Blazor circuit, which has the same host and port as the page.
    /// </summary>
    private const string ContentSecurityPolicy = "default-src 'self'; base-uri 'self'; frame-ancestors 'none'; object-src 'none'; script-src 'self' 'nonce-{nonce}'; style-src 'self' 'nonce-{nonce}'; img-src 'self' data: https://cdn.jsdelivr.net/gh/lipis/flag-icons@7.0.0/flags/; font-src 'self' data:; connect-src 'self'";

    /// <summary>
    /// The name of the cascading value that carries the document response's nonce from <c>App</c> through <c>Routes</c> to interactive
    /// components, whose circuit has no response of its own.
    /// </summary>
    internal const string NonceCascadeName = "CspNonce";

    /// <summary>
    /// Adds the security headers middleware with a sandbox policy for document artifacts and the Management Web
    /// content security policy for other requests. Document previews, downloads and Operations responses use no-store.
    /// Inline scripts and styles, and the
    /// third-party stylesheet, need the response's nonce
    /// (<see cref="ICspNonce" />, registered with <see cref="CspNonceServiceCollectionExtensions.AddCspNonce" />).
    /// </summary>
    public static IApplicationBuilder UseManagementWebSecurityHeaders(this IApplicationBuilder app)
    {
        return app
            .UseWhen(
                static context => context.Request.Path.StartsWithSegments("/operations", StringComparison.OrdinalIgnoreCase)
                    || IsDocumentArtifactDownload(context)
                    || context.GetEndpoint()?.Metadata.GetMetadata<ComponentTypeMetadata>()?.Type == typeof(Components.Pages.Documents.Details),
                static branch => branch.Use(static (context, next) =>
                {
                    context.Response.OnStarting(static state =>
                    {
                        HttpCacheHeaders.SetNoStore((HttpContext)state);
                        return Task.CompletedTask;
                    }, context);
                    return next(context);
                }))
            .UseWhen(IsDocumentArtifactDownload, branch => branch.UseSecurityHeaders(DocumentArtifactDelivery.ContentSecurityPolicy))
            .UseWhen(context => !IsDocumentArtifactDownload(context), branch => branch.UseSecurityHeaders(ContentSecurityPolicy));
    }

    private static bool IsDocumentArtifactDownload(HttpContext context) =>
        context.GetEndpoint()?.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName == DocumentArtifactProxyEndpoints.DownloadEndpointName;
}
