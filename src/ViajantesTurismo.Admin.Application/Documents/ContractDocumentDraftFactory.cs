using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>
/// Builds customer-facing booking confirmation contract drafts from read-side source data.
/// </summary>
internal static class ContractDocumentDraftFactory
{
    private const string PrimaryTravelerFieldPrefix = "primary-traveler";
    private const string FirstCompanionFieldPrefix = "companion-traveler-1";

    /// <summary>
    /// Creates the draft content for a booking and tour in the order the registered template declares, followed by the
    /// template's required legal clauses, or a failure when a field is invalid or no approved legal text exists.
    /// </summary>
    public static Result<DocumentDraftContent> Create(
        GetBookingDto booking,
        GetTourDto tour,
        DocumentTemplate template,
        DocumentBrandingSnapshotValues branding)
    {
        ArgumentNullException.ThrowIfNull(booking);
        ArgumentNullException.ThrowIfNull(tour);
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(branding);

        var fieldsResult = CreateFields(booking, tour);
        var arrangedResult = fieldsResult.IsSuccess ? template.Arrange(fieldsResult.Value) : fieldsResult;
        if (arrangedResult.IsFailure)
        {
            return arrangedResult.ConvertError<IReadOnlyList<DocumentField>, DocumentDraftContent>();
        }

        var clausesResult = template.CreateLegalClauseFields();
        if (clausesResult.IsFailure)
        {
            return clausesResult.ConvertError<IReadOnlyList<DocumentField>, DocumentDraftContent>();
        }

        return Result.Ok(new DocumentDraftContent(
            template.Id,
            template.Version,
            CreateSourceVersion(booking, tour),
            [.. arrangedResult.Value, .. clausesResult.Value],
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
            BrandingSourceRevision = branding.SourceRevision,
            TravelerCustomerIds = BookingDocumentTravelers.Of(booking)
        });
    }

    private static Result<IReadOnlyList<DocumentField>> CreateFields(GetBookingDto booking, GetTourDto tour)
    {
        var travelers = new List<FieldDefinition>(4);
        var primaryResult = AddTravelerFields(
            travelers, PrimaryTravelerFieldPrefix, "Primary traveler", booking.CustomerName, booking.PrincipalBikeType);
        if (primaryResult.IsFailure)
        {
            return primaryResult.ConvertError<IReadOnlyList<DocumentField>>();
        }

        // The booking has at most one companion today; companion field sets are numbered from 1.
        if (booking.CompanionId is not null)
        {
            var companionResult = AddTravelerFields(
                travelers, FirstCompanionFieldPrefix, "Companion traveler 1", booking.CompanionName, booking.CompanionBikeType);
            if (companionResult.IsFailure)
            {
                return companionResult.ConvertError<IReadOnlyList<DocumentField>>();
            }
        }

        var tourNameResult = RequireText("tour-name", tour.Name, AdminDomainLimits.MaxNameLength);
        if (tourNameResult.IsFailure)
        {
            return tourNameResult.ConvertError<IReadOnlyList<DocumentField>>();
        }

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

        FieldDefinition[] definitions =
        [
            new("booking-reference", "Booking reference", booking.Id.ToString("N"), DocumentPrivacyClassification.Operational, false),
            .. travelers,
            new("tour-name", "Tour", tour.Name, DocumentPrivacyClassification.Public, false),
            new("tour-dates", "Travel dates", $"{tour.StartDate:yyyy-MM-dd} to {tour.EndDate:yyyy-MM-dd}", DocumentPrivacyClassification.Public, false),
            new("included-services", "Included services", string.Join(serviceSeparator, includedServices), DocumentPrivacyClassification.Public, false),
            new("total-price", "Total price", $"{booking.Currency} {booking.TotalPrice.ToString("0.00", CultureInfo.InvariantCulture)}", DocumentPrivacyClassification.PersonalData, false),
            new("payment-status", "Payment status", booking.PaymentStatus.ToString(), DocumentPrivacyClassification.Operational, false),
            new("greeting", "Greeting", $"Dear {booking.CustomerName},", DocumentPrivacyClassification.PersonalData, true),
            new("trip-note", "Trip note", string.Empty, DocumentPrivacyClassification.PersonalData, true),
            new("support-contact", "Support contact", "Contact Viajantes Turismo support for assistance.", DocumentPrivacyClassification.Public, true),
        ];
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

    /// <summary>
    /// Adds one traveler's source-bound field set: the traveler's name and selected bike type, both personal data
    /// that staff cannot override because they come from the booking and customer records.
    /// </summary>
    private static Result AddTravelerFields(
        List<FieldDefinition> fields, string fieldPrefix, string label, string? name, BikeTypeDto? bikeType)
    {
        var nameFieldId = $"{fieldPrefix}-name";
        var nameResult = RequireText(nameFieldId, name, DocumentLimits.MaxTravelerNameLength);
        if (nameResult.IsFailure)
        {
            return nameResult;
        }

        var bikeFieldId = $"{fieldPrefix}-bike-type";
        if (bikeType is not { } bike)
        {
            return DocumentErrors.ValueRequired(bikeFieldId);
        }

        if (!Enum.IsDefined(bike))
        {
            return DocumentErrors.InvalidValue(bikeFieldId);
        }

        fields.Add(new(nameFieldId, label, name!, DocumentPrivacyClassification.PersonalData, false));
        fields.Add(new(bikeFieldId, $"{label} bike", bike.ToString(), DocumentPrivacyClassification.PersonalData, false));
        return Result.Ok();
    }

    private static Result RequireText(string fieldId, string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return DocumentErrors.ValueRequired(fieldId);
        }

        return value.Length > maxLength ? DocumentErrors.ValueTooLong(fieldId, maxLength) : Result.Ok();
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
            booking.PrincipalBikeType,
            booking.CompanionBikeType?.ToString() ?? string.Empty,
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

    private readonly record struct FieldDefinition(
        string FieldId,
        string Label,
        string Value,
        DocumentPrivacyClassification Classification,
        bool IsEditable);
}
