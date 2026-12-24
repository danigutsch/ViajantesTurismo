using SharedKernel.AspNetCore;
using ViajantesTurismo.Public.Web.Privacy;

namespace ViajantesTurismo.Public.Web;

/// <summary>Applies the Public Web security headers, including the content security policy.</summary>
internal static class PublicWebSecurityHeaders
{
    private const string PolicyBeforeScripts = "default-src 'self'; base-uri 'self'; frame-ancestors 'none'; object-src 'none'; ";

    private const string PolicyAfterScripts = "; style-src 'self'; img-src 'self' data: https:; font-src 'self' data:; connect-src 'self'";

    /// <summary>
    /// Adds middleware that sets the Public Web security headers. Scripts come from the site alone; when a third-party tag is
    /// configured, the inline scripts of the answer that carry its nonce run too.
    /// </summary>
    public static IApplicationBuilder UsePublicWebSecurityHeaders(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        return app.UseSecurityHeaders(ContentSecurityPolicy(app.ApplicationServices.GetRequiredService<PublicWebTags>()));
    }

    /// <summary>Builds the policy for the configured tags.</summary>
    internal static string ContentSecurityPolicy(PublicWebTags tags)
    {
        ArgumentNullException.ThrowIfNull(tags);

        var scripts = tags.Any
            ? $"script-src 'self' 'nonce-{AspNetCoreSecurityHeadersExtensions.NoncePlaceholder}'"
            : "script-src 'self'";
        return PolicyBeforeScripts + scripts + PolicyAfterScripts;
    }
}
