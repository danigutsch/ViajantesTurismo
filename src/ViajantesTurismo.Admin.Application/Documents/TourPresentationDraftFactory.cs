using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SharedKernel.DocumentRendering;
using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>
/// Builds tour presentations for prospective clients from public tour data: identity, dates, itinerary, inclusions,
/// pricing and a branded call to action. No booking or customer data is read.
/// </summary>
internal static class TourPresentationDraftFactory
{
    /// <summary>Creates the presentation content for a tour, or a failure when a bound field is invalid.</summary>
    public static Result<TravelDocumentDraft> Create(GetTourDto tour, DocumentTemplate template, CapturedBranding branding)
    {
        ArgumentNullException.ThrowIfNull(tour);
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(branding);

        foreach (var (fieldId, value) in new[] { ("tour-reference", tour.Identifier), ("tour-name", tour.Name) })
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return DocumentErrors.ValueRequired(fieldId).ConvertError<TravelDocumentDraft>();
            }

            if (value.Length > AdminDomainLimits.MaxNameLength)
            {
                return DocumentErrors.ValueTooLong(fieldId, AdminDomainLimits.MaxNameLength).ConvertError<TravelDocumentDraft>();
            }
        }

        var start = tour.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var end = tour.EndDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var days = tour.EndDate.DayNumber - tour.StartDate.DayNumber;
        DocumentContentField[] fields =
        [
            new("tour-reference", "Tour reference", tour.Identifier, DocumentPrivacyClassification.Public, false),
            new("tour-name", "Tour", tour.Name, DocumentPrivacyClassification.Public, false),
            new("tour-dates", "Travel dates", $"{start} to {end}", DocumentPrivacyClassification.Public, false),
            new("itinerary", "Itinerary", string.Create(CultureInfo.InvariantCulture, $"{days} days from {start} to {end}."), DocumentPrivacyClassification.Public, true),
            new("included-services", "Included services", string.Join(", ", tour.IncludedServices), DocumentPrivacyClassification.Public, false),
            new("price-double-occupancy", "Price, double occupancy", Price(tour.Currency, tour.Price), DocumentPrivacyClassification.Public, false),
            new("price-single-supplement", "Single room supplement", Price(tour.Currency, tour.SingleRoomSupplementPrice), DocumentPrivacyClassification.Public, false),
            new("price-regular-bike", "Regular bike rental", Price(tour.Currency, tour.RegularBikePrice), DocumentPrivacyClassification.Public, false),
            new("price-e-bike", "E-bike rental", Price(tour.Currency, tour.EBikePrice), DocumentPrivacyClassification.Public, false),
            new("call-to-action", "Reserve your place", "Contact Viajantes Turismo to reserve your place on this tour.", DocumentPrivacyClassification.Public, true),
        ];

        return TravelDocumentDraftFactory.Create(template, fields, tour.Id, CreateSourceVersion(tour), branding, []);
    }

    /// <summary>Computes the deterministic version of the tour data a presentation is generated from.</summary>
    internal static string CreateSourceVersion(GetTourDto tour)
    {
        ArgumentNullException.ThrowIfNull(tour);

        var source = string.Join("\n",
            tour.Id.ToString("N"),
            tour.Identifier,
            tour.Name,
            tour.StartDate.ToString("O", CultureInfo.InvariantCulture),
            tour.EndDate.ToString("O", CultureInfo.InvariantCulture),
            tour.Price.ToString(CultureInfo.InvariantCulture),
            tour.SingleRoomSupplementPrice.ToString(CultureInfo.InvariantCulture),
            tour.RegularBikePrice.ToString(CultureInfo.InvariantCulture),
            tour.EBikePrice.ToString(CultureInfo.InvariantCulture),
            tour.Currency,
            string.Join("\u001f", tour.IncludedServices));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source)));
    }

    private static string Price(string currency, decimal amount) =>
        $"{currency} {amount.ToString("0.00", CultureInfo.InvariantCulture)}";
}
