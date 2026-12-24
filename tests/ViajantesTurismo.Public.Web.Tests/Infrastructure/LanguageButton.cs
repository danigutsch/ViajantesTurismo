using System.Text.RegularExpressions;

namespace ViajantesTurismo.Public.Web.Tests.Infrastructure;

/// <summary>Reads the language switcher out of a rendered page.</summary>
internal static partial class LanguageButton
{
    /// <summary>Returns the address that the button of <paramref name="language"/> posts to; fails when the page has no such button.</summary>
    public static string Address(string page, string language)
    {
        var button = Button().Matches(page).FirstOrDefault(match => match.Groups["language"].Value == language);
        return WebUtility.HtmlDecode(button.ShouldNotBeNull($"The page has no button for {language}.").Groups["address"].Value);
    }

    [GeneratedRegex("<button type=\"submit\" formaction=\"(?<address>[^\"]+)\" lang=\"(?<language>[^\"]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex Button();
}
