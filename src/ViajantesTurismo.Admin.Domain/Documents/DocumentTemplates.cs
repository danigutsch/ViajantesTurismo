using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>
/// Registry of the current document template versions. Bump a version whenever its template changes so
/// drafts generated from the older template are rejected at approval and finalization.
/// </summary>
public static class DocumentTemplates
{
    private const int MaxLocaleSubtagLength = 8;

    /// <summary>Identifier of the tour service contract template.</summary>
    public const string TourServiceContractId = "tour-service-contract";

    /// <summary>Current version of the tour service contract template.</summary>
    public const string TourServiceContractVersion = "1";

    /// <summary>The locale the tour service contract template declares; it is the only locale it is written in.</summary>
    public const string TourServiceContractLocale = "en";

    /// <summary>Checks that a template version is the registered current version of that template.</summary>
    /// <param name="templateId">The template identifier.</param>
    /// <param name="templateVersion">The template version to check.</param>
    /// <returns><see langword="true"/> when the template is registered and the version is current.</returns>
    public static bool IsCurrent(string templateId, string templateVersion) =>
        string.Equals(templateId, TourServiceContractId, StringComparison.Ordinal) &&
        string.Equals(templateVersion, TourServiceContractVersion, StringComparison.Ordinal);

    /// <summary>
    /// Selects the locale a tour service contract is generated in. An omitted locale uses the template's declared
    /// locale; a requested locale must name a locale the template is written in, because no other language is
    /// substituted for it.
    /// </summary>
    /// <param name="requestedLocale">The requested language tag, or <see langword="null"/> when none was requested.</param>
    /// <returns>The declared template locale, or a validation failure for a malformed or unavailable locale.</returns>
    public static Result<string> SelectTourServiceContractLocale(string? requestedLocale)
    {
        if (requestedLocale is null)
        {
            return Result.Ok(TourServiceContractLocale);
        }

        if (!IsLanguageTag(requestedLocale))
        {
            return DocumentErrors.LocaleInvalid().ConvertError<string>();
        }

        // Language tags compare case-insensitively; "en" and "EN" name the same locale.
        return string.Equals(requestedLocale, TourServiceContractLocale, StringComparison.OrdinalIgnoreCase)
            ? Result.Ok(TourServiceContractLocale)
            : DocumentErrors.TemplateLocaleUnavailable(requestedLocale).ConvertError<string>();
    }

    private static bool IsLanguageTag(string value)
    {
        if (value.Length is 0 or > DocumentLimits.MaxLocaleLength)
        {
            return false;
        }

        foreach (var subtag in value.Split('-'))
        {
            if (subtag.Length is 0 or > MaxLocaleSubtagLength || !subtag.All(char.IsAsciiLetterOrDigit))
            {
                return false;
            }
        }

        return true;
    }
}
