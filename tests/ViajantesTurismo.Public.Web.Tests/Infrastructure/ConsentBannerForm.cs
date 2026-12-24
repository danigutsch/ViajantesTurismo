using System.Text.RegularExpressions;

namespace ViajantesTurismo.Public.Web.Tests.Infrastructure;

/// <summary>Reads the consent banner form out of a rendered page.</summary>
internal static partial class ConsentBannerForm
{
    /// <summary>Returns the antiforgery token of the banner form; fails when the page shows no banner.</summary>
    public static string AntiforgeryToken(string page)
    {
        var token = TokenField().Match(page);
        token.Success.ShouldBeTrue("The page shows no consent banner form.");
        return WebUtility.HtmlDecode(token.Groups["value"].Value);
    }

    /// <summary>Returns the markup of the banner; fails when the page shows none.</summary>
    public static string Banner(string page)
    {
        var banner = BannerSection().Match(page);
        banner.Success.ShouldBeTrue("The page shows no consent banner.");
        return banner.Value;
    }

    [GeneratedRegex("<section [^>]*role=\"dialog\".*?</section>", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex BannerSection();

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"(?<value>[^\"]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex TokenField();
}
