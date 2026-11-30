using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace ViajantesTurismo.Management.Web.Components.Pages.Operations;

/// <summary>Reads and shows the UTC instants an operator types into an Operations form.</summary>
internal static class OperationsInstant
{
    /// <summary>The example every form and message shows.</summary>
    internal const string Example = "2026-11-30T09:00:00Z";

    // ISO 8601 with a date, a time and an explicit UTC designator. A local time or another offset is refused, not converted.
    private static readonly string[] Formats =
    [
        "yyyy-MM-dd'T'HH:mm'Z'",
        "yyyy-MM-dd'T'HH:mm:ss'Z'",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'",
        "yyyy-MM-dd'T'HH:mmzzz",
        "yyyy-MM-dd'T'HH:mm:sszzz",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz",
    ];

    /// <summary>Reads an ISO 8601 UTC instant such as <c>2026-11-30T09:00:00Z</c>.</summary>
    /// <param name="text">The typed text; surrounding white space is ignored.</param>
    /// <param name="instant">The instant, when the text is one.</param>
    /// <returns><see langword="true" /> when the text is a UTC instant.</returns>
    internal static bool TryParse([NotNullWhen(true)] string? text, out DateTimeOffset instant)
    {
        instant = default;
        return text is not null
            && DateTimeOffset.TryParseExact(text.Trim(), Formats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out instant)
            && instant.Offset == TimeSpan.Zero;
    }

    /// <summary>Formats an instant in UTC for display.</summary>
    /// <param name="value">The instant.</param>
    /// <returns>The instant as <c>yyyy-MM-dd HH:mm:ssZ</c>.</returns>
    internal static string Display(DateTimeOffset value) => value.UtcDateTime.ToString("u", CultureInfo.InvariantCulture);
}
