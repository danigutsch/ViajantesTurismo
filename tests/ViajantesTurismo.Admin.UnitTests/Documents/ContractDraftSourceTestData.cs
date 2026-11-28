using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.UnitTests.Documents;

/// <summary>Booking and tour source variations for contract draft factory tests.</summary>
internal static class ContractDraftSourceTestData
{
    /// <summary>Creates the current tour service contract draft with a fixed usable branding snapshot.</summary>
    public static Result<DocumentDraftContent> CreateDraft(GetBookingDto booking, GetTourDto tour) =>
        ContractDocumentDraftFactory.Create(
            booking,
            tour,
            DocumentTemplates.TourServiceContractId,
            DocumentTemplates.TourServiceContractVersion,
            DocumentBrandingSnapshotFactory.FromProjection(
                DocumentBrandingTestData.ProjectionMatching(DocumentDraftTestData.CreateBrandingSettings(), 1)));

    /// <summary>Replaces one named traveler or tour source value.</summary>
    /// <param name="booking">The booking to vary.</param>
    /// <param name="tour">The tour to vary.</param>
    /// <param name="source">The source value: primary-name, companion-name, or tour-name.</param>
    /// <param name="value">The replacement value.</param>
    public static (GetBookingDto Booking, GetTourDto Tour) WithSourceValue(
        GetBookingDto booking, GetTourDto tour, string source, string? value) => source switch
        {
            "primary-name" => (booking with { CustomerName = value! }, tour),
            "companion-name" => (booking with { CompanionName = value }, tour),
            "tour-name" => (booking, tour with { Name = value! }),
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, "Unsupported contract source value."),
        };

    /// <summary>Asserts one source-bound, non-editable personal-data field.</summary>
    public static void ShouldBeSourceBoundPersonalData(
        IReadOnlyList<DocumentField> fields, string fieldId, string label, string value)
    {
        var field = fields.ShouldHaveSingleItem(item => item.FieldId == fieldId);
        field.Label.ShouldBe(label);
        field.Value.ShouldBe(value);
        field.PrivacyClassification.ShouldBe(DocumentPrivacyClassification.PersonalData);
        field.IsEditable.ShouldBeFalse();
    }
}
