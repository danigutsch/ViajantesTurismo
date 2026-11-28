using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>
/// Builds customer-facing booking confirmation contract drafts from read-side source data.
/// </summary>
internal static class ContractDocumentDraftFactory
{
    /// <summary>Template identifier of the default tour service contract.</summary>
    public const string DefaultTemplateId = DocumentTemplates.TourServiceContractId;
    /// <summary>Version of the default tour service contract template.</summary>
    public const string DefaultTemplateVersion = DocumentTemplates.TourServiceContractVersion;

    /// <summary>Creates the draft content for a booking and tour, or a failure when a field is invalid.</summary>
    public static Result<DocumentDraftContent> Create(
        GetBookingDto booking,
        GetTourDto tour,
        string templateId,
        string templateVersion,
        DocumentBrandingSnapshotValues branding)
    {
        ArgumentNullException.ThrowIfNull(booking);
        ArgumentNullException.ThrowIfNull(tour);
        ArgumentNullException.ThrowIfNull(branding);

        var fieldsResult = CreateFields(booking, tour);
        if (fieldsResult.IsFailure)
        {
            return fieldsResult.ConvertError<IReadOnlyList<DocumentField>, DocumentDraftContent>();
        }

        return Result.Ok(new DocumentDraftContent(
            templateId,
            templateVersion,
            CreateSourceVersion(booking, tour),
            fieldsResult.Value,
            branding.Version,
            branding.BrandName,
            branding.LogoUri,
            branding.PrimaryColor,
            branding.AccentColor,
            branding.BackgroundColor,
            branding.TextColor,
            branding.HeadingFontFamily,
            branding.BodyFontFamily,
            branding.FooterText)
        {
            BrandingSourceRevision = branding.SourceRevision
        });
    }

    private static Result<IReadOnlyList<DocumentField>> CreateFields(GetBookingDto booking, GetTourDto tour)
    {
        // The included services alone must fit after the HTML renderer escapes their text.
        const string serviceSeparator = ", ";
        var includedServices = tour.IncludedServices;
        var separatorBytes = (long)Math.Max(0, includedServices.Count - 1) * serviceSeparator.Length;
        using var serviceBytes = new EscapedTextByteCounter(separatorBytes);
        foreach (var service in includedServices)
        {
            // Reject a service that cannot fit even before encoding it.
            if (Encoding.UTF8.GetByteCount(service.AsSpan()) > DocumentLimits.MaxFinalizedArtifactBytes - serviceBytes.ByteCount)
            {
                return DocumentErrors.ArtifactContentTooLarge().ConvertError<IReadOnlyList<DocumentField>>();
            }

            WebUtility.HtmlEncode(service, serviceBytes);
            if (serviceBytes.ByteCount > DocumentLimits.MaxFinalizedArtifactBytes)
            {
                return DocumentErrors.ArtifactContentTooLarge().ConvertError<IReadOnlyList<DocumentField>>();
            }
        }

        var definitions = new (string FieldId, string Label, string Value, DocumentPrivacyClassification Classification, bool IsEditable)[]
        {
            ("booking-reference", "Booking reference", booking.Id.ToString("N"), DocumentPrivacyClassification.Operational, false),
            ("customer-name", "Customer", booking.CustomerName, DocumentPrivacyClassification.PersonalData, false),
            ("companion-name", "Companion", booking.CompanionName ?? string.Empty, DocumentPrivacyClassification.PersonalData, false),
            ("tour-name", "Tour", tour.Name, DocumentPrivacyClassification.Public, false),
            ("tour-dates", "Travel dates", $"{tour.StartDate:yyyy-MM-dd} to {tour.EndDate:yyyy-MM-dd}", DocumentPrivacyClassification.Public, false),
            ("included-services", "Included services", string.Join(serviceSeparator, includedServices), DocumentPrivacyClassification.Public, false),
            ("total-price", "Total price", $"{booking.Currency} {booking.TotalPrice.ToString("0.00", CultureInfo.InvariantCulture)}", DocumentPrivacyClassification.PersonalData, false),
            ("payment-status", "Payment status", booking.PaymentStatus.ToString(), DocumentPrivacyClassification.Operational, false),
            ("greeting", "Greeting", $"Dear {booking.CustomerName},", DocumentPrivacyClassification.PersonalData, true),
            ("trip-note", "Trip note", string.Empty, DocumentPrivacyClassification.PersonalData, true),
            ("support-contact", "Support contact", "Contact Viajantes Turismo support for assistance.", DocumentPrivacyClassification.Public, true),
        };
        var fields = new List<DocumentField>(definitions.Length);
        foreach (var (FieldId, Label, Value, Classification, IsEditable) in definitions)
        {
            var fieldResult = DocumentField.Create(FieldId, Label, Value, Classification, IsEditable);
            if (fieldResult.IsFailure)
            {
                return fieldResult.ConvertError<DocumentField, IReadOnlyList<DocumentField>>();
            }

            fields.Add(fieldResult.Value);
        }

        return Result.Ok<IReadOnlyList<DocumentField>>(fields);
    }

    /// <summary>Computes the deterministic version of the booking and tour data a draft is generated from.</summary>
    internal static string CreateSourceVersion(GetBookingDto booking, GetTourDto tour)
    {
        var source = string.Join("\n",
            booking.Id.ToString("N"),
            booking.CustomerId.ToString("N"),
            booking.CustomerName,
            booking.CompanionId?.ToString("N") ?? string.Empty,
            booking.CompanionName ?? string.Empty,
            booking.BookingDate.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
            booking.Status,
            booking.PaymentStatus,
            booking.TotalPrice.ToString(CultureInfo.InvariantCulture),
            booking.Currency,
            tour.Id.ToString("N"),
            tour.Identifier,
            tour.Name,
            tour.StartDate.ToString("O", CultureInfo.InvariantCulture),
            tour.EndDate.ToString("O", CultureInfo.InvariantCulture),
            string.Join("\u001f", tour.IncludedServices));
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(source));
        return Convert.ToHexString(hash);
    }

    private sealed class EscapedTextByteCounter(long initialByteCount) : TextWriter
    {
        public override Encoding Encoding => Encoding.UTF8;

        public long ByteCount
        {
            get; private set;
        } = initialByteCount;

        // WebUtility writes the original string or the span of its escaped text.
        public override void Write(string? value) => Write(value.AsSpan());

        public override void Write(ReadOnlySpan<char> buffer) => ByteCount += Encoding.GetByteCount(buffer);
    }
}
