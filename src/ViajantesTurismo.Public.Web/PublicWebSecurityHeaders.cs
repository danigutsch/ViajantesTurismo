using SharedKernel.AspNetCore;
using SharedKernel.Blazor.Consent;

namespace ViajantesTurismo.Public.Web;

/// <summary>Applies the Public Web security headers, including the content security policy.</summary>
internal static class PublicWebSecurityHeaders
{
    /// <summary>
    /// Adds middleware that sets the Public Web security headers. Everything comes from the site alone; when a third-party tag is
    /// configured, the policy also admits the sources that tag needs and the inline scripts of the answer that carry its nonce.
    /// </summary>
    public static IApplicationBuilder UsePublicWebSecurityHeaders(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        return app.UseSecurityHeaders(ContentSecurityPolicy(app.ApplicationServices.GetRequiredService<TagContentSecurityPolicy>()));
    }

    /// <summary>Builds the policy for the sources of the configured tags.</summary>
    internal static string ContentSecurityPolicy(TagContentSecurityPolicy tags)
    {
        ArgumentNullException.ThrowIfNull(tags);

        string[] nonce = tags.ScriptSources.Count > 0 ? [$"'nonce-{AspNetCoreSecurityHeadersExtensions.NoncePlaceholder}'"] : [];
        var policy = "default-src 'self'; base-uri 'self'; frame-ancestors 'none'; object-src 'none'; "
            + Directive("script-src 'self'", [.. nonce, .. tags.ScriptSources])
            + "; style-src 'self'; "
            + Directive("img-src 'self' data: https:", tags.ImageSources)
            + "; font-src 'self' data:; "
            + Directive("connect-src 'self'", tags.ConnectSources);
        return tags.FrameSources.Count > 0 ? policy + "; " + Directive("frame-src 'self'", tags.FrameSources) : policy;
    }

    private static string Directive(string own, IReadOnlyList<string> added) => string.Join(' ', [own, .. added]);
}
