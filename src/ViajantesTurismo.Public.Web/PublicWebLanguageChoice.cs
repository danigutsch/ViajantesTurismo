using System.Diagnostics.CodeAnalysis;
using System.Text;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;
using SharedKernel.AspNetCore.Localization;
using SharedKernel.BuildingBlocks;

namespace ViajantesTurismo.Public.Web;

/// <summary>
/// The visitor's explicit language switch: a form post that remembers the chosen language for the browser session and leads to the
/// same page in that language. Nothing else on the site remembers a language.
/// </summary>
/// <remarks>
/// The framework's cross-origin check (<c>Sec-Fetch-Site</c>, else <c>Origin</c>) refuses a post from another site. An antiforgery
/// token would put its cookie on every page that shows the switcher and keep every page out of shared caches.
/// </remarks>
internal static class PublicWebLanguageChoice
{
    /// <summary>The path below which each URL culture has its endpoint.</summary>
    public const string Prefix = "/language";

    /// <summary>Gets the address that chooses a language and returns to a page.</summary>
    /// <param name="culture">The chosen URL culture.</param>
    /// <param name="escapedPage">The page path without culture and its query, URL-escaped and starting with <c>/</c>.</param>
    public static string Address(ContentCulture culture, string escapedPage)
    {
        ArgumentNullException.ThrowIfNull(culture);

        return $"{Prefix}/{culture.Value}?page={Uri.EscapeDataString(escapedPage)}";
    }

    /// <summary>Maps the endpoint of the language switch.</summary>
    public static IEndpointConventionBuilder MapLanguageChoice(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        return app.MapPost(Prefix + "/{culture}", Choose);
    }

    private static async Task<IResult> Choose(string culture, string? page, HttpContext httpContext, ICsrfProtection csrfProtection)
    {
        PublicWebHttpCache.SetNoStore(httpContext);
        var origin = await csrfProtection.ValidateAsync(httpContext);
        if (!origin.IsAllowed)
        {
            return Results.BadRequest();
        }

        var chosen = PublicSiteCultures.Supported.Cultures.FirstOrDefault(supported => supported.Value == culture);
        if (chosen is null)
        {
            return Results.NotFound();
        }

        httpContext.Response.RememberCulture(chosen, PublicSiteCultures.Supported);
        return Results.LocalRedirect(PublicSiteCultures.Localize(chosen, IsLocalPage(page) ? page : "/"));
    }

    private static bool IsLocalPage([NotNullWhen(true)] string? page) =>
        page is ['/', ..] && Ascii.IsValid(page) && RedirectHttpResult.IsLocalUrl(page);
}
