using System.Net.Mail;

namespace ViajantesTurismo.Public.Web.Privacy;

/// <summary>
/// The controller named in the privacy notice: the company that decides why and how visitor data is processed. The values come
/// from configuration under <see cref="SectionName"/>; the repository holds none.
/// </summary>
internal sealed class PrivacyController
{
    /// <summary>The configuration section of the controller details.</summary>
    public const string SectionName = "PublicWeb:Privacy:Controller";

    /// <summary>Gets or sets the registered legal name of the company.</summary>
    public string? LegalName
    {
        get; set;
    }

    /// <summary>Gets or sets the company's tax identification number (NIPC).</summary>
    public string? TaxNumber
    {
        get; set;
    }

    /// <summary>Gets or sets the postal address of the company.</summary>
    public string? PostalAddress
    {
        get; set;
    }

    /// <summary>Gets or sets the e-mail address that answers privacy requests.</summary>
    public string? Email
    {
        get; set;
    }

    /// <summary>Gets whether every detail is present and the e-mail address is one.</summary>
    public bool IsComplete =>
        !string.IsNullOrWhiteSpace(LegalName)
        && !string.IsNullOrWhiteSpace(TaxNumber)
        && !string.IsNullOrWhiteSpace(PostalAddress)
        && MailAddress.TryCreate(Email, out _);
}
