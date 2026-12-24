namespace ViajantesTurismo.Public.Web.Privacy;

/// <summary>The addresses and titles of the cookie policy and the privacy notice, shared by the pages, the banner and the footer.</summary>
internal static class PrivacyPages
{
    /// <summary>The path of the cookie policy, without culture.</summary>
    public const string CookiePolicyPath = "/cookies";

    /// <summary>The path of the privacy notice, without culture.</summary>
    public const string PrivacyNoticePath = "/privacy";

    /// <summary>The element id of the cookie preferences on the cookie policy, which the footer links to.</summary>
    public const string PreferencesId = "cookie-preferences";

    /// <summary>Gets the address of the cookie preferences in the page's language.</summary>
    public static string PreferencesAddress(PublicPageCulture culture)
    {
        ArgumentNullException.ThrowIfNull(culture);

        return culture.Localize(CookiePolicyPath) + "#" + PreferencesId;
    }

    /// <summary>Gets the title of the cookie policy in the page's language.</summary>
    public static string CookiePolicyTitle(PublicPageCulture culture)
    {
        ArgumentNullException.ThrowIfNull(culture);

        return culture.IsPortuguese ? "Política de cookies" : "Cookie policy";
    }

    /// <summary>Gets the title of the privacy notice in the page's language.</summary>
    public static string PrivacyNoticeTitle(PublicPageCulture culture)
    {
        ArgumentNullException.ThrowIfNull(culture);

        return culture.IsPortuguese ? "Aviso de privacidade" : "Privacy notice";
    }
}
