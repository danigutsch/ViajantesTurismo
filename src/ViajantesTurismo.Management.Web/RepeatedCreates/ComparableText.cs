using SharedKernel.BuildingBlocks;
using SharedKernel.InputNormalization;

namespace ViajantesTurismo.Management.Web.RepeatedCreates;

/// <summary>Writes typed text as the API stores it, so typed and stored values can be compared. It never changes what is sent.</summary>
internal static class ComparableText
{
    /// <summary>Returns the stored form of one line of text. Blank text is empty.</summary>
    public static string Line(string? value) => StringSanitizer.Sanitize(value) ?? string.Empty;

    /// <summary>Returns the stored form of text that keeps its lines. Blank text is empty.</summary>
    public static string Notes(string? value) => StringSanitizer.SanitizeNotes(value) ?? string.Empty;

    /// <summary>Returns the stored form of an e-mail address.</summary>
    public static string Email(string value) => EmailAddress.Create(value) is { IsSuccess: true } email ? email.Value.Value : Line(value);

    /// <summary>Returns the stored form of a phone number.</summary>
    public static string Phone(string value) => PhoneNumber.Create(value) is { IsSuccess: true } phone ? phone.Value.Value : Line(value);
}
