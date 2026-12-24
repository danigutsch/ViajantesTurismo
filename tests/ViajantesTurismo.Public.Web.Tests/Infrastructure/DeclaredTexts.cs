using SharedKernel.Privacy;

namespace ViajantesTurismo.Public.Web.Tests.Infrastructure;

/// <summary>Reads the texts, all in English, that the declarations of a privacy catalog state.</summary>
internal static class DeclaredTexts
{
    /// <summary>Every purpose, cookie purpose, data category and region.</summary>
    public static IReadOnlyCollection<string> Of(PrivacyCatalog catalog) =>
    [
        .. OfProcessing(catalog),
        .. catalog.Declarations.SelectMany(static declaration => declaration.Cookies).Select(static cookie => cookie.Purpose),
        .. catalog.Declarations.Select(static declaration => declaration.Processor?.Region).OfType<string>()
    ];

    /// <summary>Every purpose and data category.</summary>
    public static IReadOnlyCollection<string> OfProcessing(PrivacyCatalog catalog) =>
    [
        .. catalog.Declarations.Select(static declaration => declaration.Purpose),
        .. catalog.Declarations.SelectMany(static declaration => declaration.DataCategories)
    ];
}
