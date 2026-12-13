using System.Globalization;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>Builds document drafts, lineages and content for infrastructure tests.</summary>
internal static class DocumentDraftInfrastructureTestData
{
    /// <summary>Gets the synthetic principal traveler that the default content records.</summary>
    public static Guid TravelerCustomerId { get; } = new("0193a3c1-6b1e-7c3a-9f0e-5d2b7a4c8e12");

    /// <summary>
    /// Creates draft content for the tour service contract template at the given template version, generated for the
    /// given travelers or, by default, for one synthetic traveler.
    /// </summary>
    public static DocumentDraftContent CreateContent(string templateVersion = "1", IReadOnlyList<Guid>? travelerCustomerIds = null) => new(
        "tour-service-contract",
        templateVersion,
        Guid.CreateVersion7().ToString("N"),
        [
            DocumentField.Create("booking-reference", "Booking reference", "ABC123", DocumentPrivacyClassification.Operational, false).Value,
            DocumentField.Create("greeting", "Greeting", "Dear customer", DocumentPrivacyClassification.PersonalData, true).Value,
        ],
        Guid.CreateVersion7().ToString("N"),
        "Viajantes Turismo",
        DocumentLogoTestData.DataUri,
        "#000000",
        "#000000",
        "#ffffff",
        "#000000",
        "system-ui, sans-serif",
        "system-ui, sans-serif",
        "Viajantes Turismo")
    {
        BrandingSourceRevision = 1,
        TravelerCustomerIds = travelerCustomerIds ?? [TravelerCustomerId]
    };

    /// <summary>Creates a fixed audit context for document operations.</summary>
    public static DocumentAuditContext CreateAuditContext() => DocumentAuditContext.Create(
        "9c5ff2e6-8b35-4f78-9df3-ef15af8e92a4",
        "9a3ca841b4354928861c660a6e4e1b99").Value;

    /// <summary>Creates a lineage holding one revision and no pending domain events.</summary>
    public static DocumentLineage CreateLineage(DateTime createdAt, Guid? bookingId = null, IReadOnlyList<Guid>? travelerCustomerIds = null)
    {
        var result = DocumentLineage.Create(
            Guid.CreateVersion7(),
            bookingId ?? Guid.CreateVersion7(),
            DocumentType.BookingConfirmationContract,
            DocumentAudience.Customer,
            CreateContent(travelerCustomerIds: travelerCustomerIds),
            createdAt,
            CreateAuditContext());
        result.IsSuccess.ShouldBeTrue();
        result.Value.ClearDomainEvents();
        return result.Value;
    }

    /// <summary>Creates a tour presentation lineage holding one revision and no pending domain events.</summary>
    public static DocumentLineage CreateTourLineage(DateTime createdAt, Guid tourId)
    {
        var result = DocumentLineage.CreateForTour(
            Guid.CreateVersion7(),
            tourId,
            DocumentType.TourPresentation,
            DocumentAudience.Prospect,
            CreateContent(travelerCustomerIds: []),
            createdAt,
            CreateAuditContext());
        result.IsSuccess.ShouldBeTrue();
        result.Value.ClearDomainEvents();
        return result.Value;
    }

    /// <summary>Creates a lineage whose single revision is approved and ready to finalize.</summary>
    public static DocumentLineage CreateApprovedLineage(DateTime createdAt)
    {
        var lineage = CreateLineage(createdAt);
        var documentId = lineage.Revisions.ShouldHaveSingleItem().Id;
        var auditContext = CreateAuditContext();
        lineage.BeginReview(documentId, createdAt, auditContext).IsSuccess.ShouldBeTrue();
        lineage.Approve(documentId, createdAt, auditContext).IsSuccess.ShouldBeTrue();
        lineage.ClearDomainEvents();
        return lineage;
    }

    /// <summary>Creates a lineage with the given number of revisions, one minute apart, each with a distinct template version.</summary>
    public static DocumentLineage CreateLineageWithRevisions(DateTime firstCreatedAt, int revisionCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(revisionCount, 1);

        var lineage = CreateLineage(firstCreatedAt);
        var previous = lineage.Revisions.ShouldHaveSingleItem();
        var auditContext = CreateAuditContext();

        for (var revision = 2; revision <= revisionCount; revision++)
        {
            var result = lineage.CreateRevision(
                previous.Id,
                CreateContent(revision.ToString(CultureInfo.InvariantCulture)),
                firstCreatedAt.AddMinutes(revision - 1),
                auditContext);
            result.IsSuccess.ShouldBeTrue();
            previous = result.Value;
        }

        lineage.ClearDomainEvents();
        return lineage;
    }

    /// <summary>Creates an unfinalized contract draft with a booking reference and a personal-data greeting field.</summary>
    public static DocumentDraft CreateDraft(DateTime createdAt, Guid? bookingId = null, string? sourceVersion = null)
    {
        var result = DocumentDraftBuilder.Create(
            bookingId ?? Guid.CreateVersion7(),
            DocumentType.BookingConfirmationContract,
            DocumentAudience.Customer,
            "tour-service-contract",
            "1",
            sourceVersion ?? Guid.CreateVersion7().ToString("N"),
            [
                DocumentField.Create("booking-reference", "Booking reference", "ABC123", DocumentPrivacyClassification.Operational, false).Value,
                DocumentField.Create("greeting", "Greeting", "Dear customer", DocumentPrivacyClassification.PersonalData, true).Value,
            ],
            Guid.CreateVersion7().ToString("N"),
            "Viajantes Turismo",
            DocumentLogoTestData.DataUri,
            brandingSourceRevision: 1,
            createdAt);

        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }

    /// <summary>Creates a draft and moves it through review and approval to finalized.</summary>
    public static DocumentDraft CreateFinalizedDraft(DateTime createdAt, Guid? bookingId = null)
    {
        var document = CreateDraft(createdAt, bookingId);
        document.BeginReview(createdAt).IsSuccess.ShouldBeTrue();
        document.Approve(createdAt).IsSuccess.ShouldBeTrue();
        document.Finalize("artifact"u8.ToArray(), createdAt, TestRenderer.Version).IsSuccess.ShouldBeTrue();
        return document;
    }
}
