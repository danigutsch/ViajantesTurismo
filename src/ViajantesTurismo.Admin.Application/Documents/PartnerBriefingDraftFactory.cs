using System.Globalization;
using SharedKernel.DocumentRendering;
using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>
/// Builds partner briefings from the booking and tour sources. Only the template's allowlisted operations fields are
/// bound: no customer or companion name, contact detail, note, price or payment state reaches a partner.
/// </summary>
internal static class PartnerBriefingDraftFactory
{
    /// <summary>Gets the partner field allowlist, which is the registered partner template's field order.</summary>
    public static IReadOnlyList<string> FieldAllowlist => DocumentTemplates.TourPartnerBriefing.FieldOrder;

    /// <summary>Creates the partner briefing content, or a failure when a bound field is invalid.</summary>
    public static Result<TravelDocumentDraft> Create(
        GetBookingDto booking,
        GetTourDto tour,
        DocumentTemplate template,
        CapturedBranding branding)
    {
        ArgumentNullException.ThrowIfNull(booking);
        ArgumentNullException.ThrowIfNull(tour);
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(branding);

        if (string.IsNullOrWhiteSpace(tour.Name))
        {
            return DocumentErrors.ValueRequired("tour-name").ConvertError<TravelDocumentDraft>();
        }

        if (tour.Name.Length > AdminDomainLimits.MaxNameLength)
        {
            return DocumentErrors.ValueTooLong("tour-name", AdminDomainLimits.MaxNameLength).ConvertError<TravelDocumentDraft>();
        }

        BikeTypeDto?[] bikes = booking.CompanionId is null
            ? [booking.PrincipalBikeType]
            : [booking.PrincipalBikeType, booking.CompanionBikeType];
        DocumentContentField[] fields =
        [
            new("booking-reference", "Booking reference", booking.Id.ToString("N"), DocumentPrivacyClassification.Operational, false),
            new("tour-name", "Tour", tour.Name, DocumentPrivacyClassification.Public, false),
            new("tour-dates", "Travel dates", $"{tour.StartDate:yyyy-MM-dd} to {tour.EndDate:yyyy-MM-dd}", DocumentPrivacyClassification.Public, false),
            new("included-services", "Included services", string.Join(", ", tour.IncludedServices), DocumentPrivacyClassification.Public, false),
            new("traveler-count", "Travelers", Count(bikes.Length), DocumentPrivacyClassification.Operational, false),
            new("regular-bike-count", "Regular bikes", Count(bikes.Count(bike => bike == BikeTypeDto.Regular)), DocumentPrivacyClassification.Operational, false),
            new("e-bike-count", "E-bikes", Count(bikes.Count(bike => bike == BikeTypeDto.EBike)), DocumentPrivacyClassification.Operational, false),
            new("partner-instructions", "Partner instructions", string.Empty, DocumentPrivacyClassification.Operational, true),
        ];

        return TravelDocumentDraftFactory.Create(
            template,
            fields,
            booking.Id,
            ContractDocumentDraftFactory.CreateSourceVersion(booking, tour),
            branding,
            BookingDocumentTravelers.Of(booking));
    }

    private static string Count(int value) => value.ToString(CultureInfo.InvariantCulture);
}
