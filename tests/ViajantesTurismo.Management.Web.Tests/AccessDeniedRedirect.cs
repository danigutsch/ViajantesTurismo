using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;

namespace ViajantesTurismo.Management.Web.Tests;

/// <summary>Builds the cookie handler's access-denied redirect as the framework would raise it.</summary>
internal static class AccessDeniedRedirect
{
    /// <summary>A browser opening a page: a GET that accepts HTML, writing to <paramref name="body" />.</summary>
    public static DefaultHttpContext BrowserNavigation(Stream body)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Method = "GET";
        httpContext.Request.Headers.Accept = "text/html,application/xhtml+xml";
        httpContext.Response.Body = body;
        return httpContext;
    }

    /// <summary>The redirect to the access-denied page for <paramref name="httpContext" />.</summary>
    public static RedirectContext<CookieAuthenticationOptions> For(CookieAuthenticationOptions options, HttpContext httpContext)
    {
        var scheme = new AuthenticationScheme(CookieAuthenticationDefaults.AuthenticationScheme, null, typeof(CookieAuthenticationHandler));
        return new RedirectContext<CookieAuthenticationOptions>(
            httpContext, scheme, options, new AuthenticationProperties(), "/Account/AccessDenied");
    }
}
