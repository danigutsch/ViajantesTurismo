using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Test data for document lineages.</summary>
internal static class DocumentLineageTestData
{
    /// <summary>Gets the synthetic principal traveler that the default content records.</summary>
    public static Guid TravelerCustomerId { get; } = new("0193a3c1-6b1e-7c3a-9f0e-5d2b7a4c8e11");

    /// <summary>Creates draft content for the service contract template at the given version, generated for one traveler.</summary>
    public static DocumentDraftContent CreateContent(string templateVersion = "1", string? sourceVersion = null) => new(
        "tour-service-contract",
        templateVersion,
        sourceVersion ?? $"SOURCE-VERSION-{templateVersion}",
        [
            DocumentField.Create(
                "booking-reference",
                "Booking reference",
                "ABC123",
                DocumentPrivacyClassification.Operational,
                false).Value,
            DocumentField.Create(
                "greeting",
                "Greeting",
                "Dear customer",
                DocumentPrivacyClassification.PersonalData,
                true).Value,
        ],
        "BRANDING-VERSION",
        "Viajantes Turismo",
        DocumentLogoTestData.DataUri,
        "#102030",
        "#405060",
        "#ffffff",
        "#111111",
        "Montserrat",
        "Inter",
        "Viajantes Turismo")
    {
        BrandingSourceRevision = 1,
        TravelerCustomerIds = [TravelerCustomerId]
    };

    /// <summary>Creates draft content for a tour document, which names no traveler.</summary>
    public static DocumentDraftContent CreateTourContent(string templateVersion = "1", string? sourceVersion = null)
    {
        var content = CreateContent(templateVersion, sourceVersion);
        return content with
        {
            TravelerCustomerIds = []
        };
    }

    /// <summary>Creates a valid contract lineage with its creation domain events cleared.</summary>
    public static DocumentLineage Create(Guid? bookingId = null, DateTime? now = null)
    {
        var result = DocumentLineage.Create(
            Guid.CreateVersion7(),
            bookingId ?? Guid.CreateVersion7(),
            DocumentType.BookingConfirmationContract,
            DocumentAudience.Customer,
            CreateContent(),
            now ?? new DateTime(2026, 7, 20, 0, 0, 0, DateTimeKind.Utc),
            DocumentAuditTestData.CreateContext());
        result.IsSuccess.ShouldBeTrue();
        result.Value.ClearDomainEvents();
        return result.Value;
    }

    /// <summary>Creates draft content generated for the given travelers.</summary>
    public static DocumentDraftContent CreateContentFor(IReadOnlyList<Guid> travelerCustomerIds, string templateVersion = "1")
    {
        var content = CreateContent(templateVersion);
        return content with
        {
            TravelerCustomerIds = travelerCustomerIds
        };
    }

    /// <summary>Tries to create a contract lineage whose first revision is generated for the given travelers.</summary>
    public static Result<DocumentLineage> CreateForTravelers(IReadOnlyList<Guid> travelerCustomerIds) => DocumentLineage.Create(
        Guid.CreateVersion7(),
        Guid.CreateVersion7(),
        DocumentType.BookingConfirmationContract,
        DocumentAudience.Customer,
        CreateContentFor(travelerCustomerIds),
        new DateTime(2026, 11, 29, 0, 0, 0, DateTimeKind.Utc),
        DocumentAuditTestData.CreateContext());
}
