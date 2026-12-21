using SharedKernel.DocumentRendering;
using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Testing.Builders;

/// <summary>Creates valid travel documents and the drafts they are generated from.</summary>
public static class TravelDocumentBuilder
{
    /// <summary>The version of the booking or tour that drafts record by default.</summary>
    public const string SourceVersion = "SOURCE-VERSION";

    /// <summary>Gets the synthetic principal traveler that booking drafts name by default.</summary>
    public static Guid TravelerCustomerId { get; } = new("0193a3c1-6b1e-7c3a-9f0e-5d2b7a4c8e11");

    /// <summary>Gets a valid captured branding with the test logo.</summary>
    public static DocumentBrandingSnapshot Branding
    {
        get;
    } = new(
        "BRANDING-VERSION",
        "Viajantes Turismo",
        DocumentLogoTestData.DataUri,
        "#102030",
        "#405060",
        "#ffffff",
        "#111111",
        "Montserrat",
        "Inter",
        "Viajantes Turismo");

    /// <summary>Gets a read-only booking reference and an editable greeting.</summary>
    public static IReadOnlyList<DocumentContentField> Fields { get; } = [Reference("ABC123"), Greeting("Dear customer")];

    /// <summary>Creates the read-only booking reference field.</summary>
    /// <param name="value">The generated value.</param>
    public static DocumentContentField Reference(string value) =>
        new("booking-reference", "Booking reference", value, DocumentPrivacyClassification.Operational, IsEditable: false);

    /// <summary>Creates the editable greeting field.</summary>
    /// <param name="value">The generated value.</param>
    public static DocumentContentField Greeting(string value) =>
        new("greeting", "Greeting", value, DocumentPrivacyClassification.PersonalData, IsEditable: true);

    /// <summary>Creates content with one section.</summary>
    /// <param name="fields">The fields, or the default ones.</param>
    /// <param name="branding">The captured branding, or the default one.</param>
    public static DocumentContent Content(IReadOnlyList<DocumentContentField>? fields = null, DocumentBrandingSnapshot? branding = null) =>
        new("en", "Tour service contract", [new DocumentContentSection("Contract details", fields ?? Fields)], branding ?? Branding);

    /// <summary>Creates a draft of the service contract template for one traveler.</summary>
    /// <param name="sourceId">The booking.</param>
    /// <param name="templateVersion">The template version.</param>
    /// <param name="sourceVersion">The source version.</param>
    /// <param name="content">The content, or the default one.</param>
    public static TravelDocumentDraft Draft(
        Guid sourceId, string templateVersion = "1", string sourceVersion = SourceVersion, DocumentContent? content = null) =>
        new(
            new DocumentOrigin(sourceId, sourceVersion, "tour-service-contract", templateVersion),
            content ?? Content())
        {
            BrandingSourceRevision = 1,
            TravelerCustomerIds = [TravelerCustomerId],
        };

    /// <summary>Creates a stored booking document whose first revision is a generated draft.</summary>
    /// <param name="bookingId">The booking, or a new identifier.</param>
    /// <param name="createdAt">When the draft was generated.</param>
    /// <param name="type">The document type.</param>
    /// <param name="draft">The draft, or the default one for the booking.</param>
    /// <param name="templateVersion">The template version of the default draft.</param>
    public static TravelDocument Create(
        Guid? bookingId = null,
        DateTimeOffset? createdAt = null,
        DocumentType type = DocumentType.BookingConfirmationContract,
        TravelDocumentDraft? draft = null,
        string templateVersion = "1")
    {
        var document = TravelDocument.Create(
            Guid.CreateVersion7(),
            type,
            DocumentAudience.Customer,
            draft ?? Draft(bookingId ?? Guid.CreateVersion7(), templateVersion),
            createdAt ?? new DateTimeOffset(2026, 7, 20, 0, 0, 0, TimeSpan.Zero),
            AuditContext()).Value;
        document.Lineage.ClearPendingAuditEntries();
        return document;
    }

    /// <summary>Creates a stored booking document whose only revision was reviewed and approved.</summary>
    /// <param name="approvedAt">When the revision was approved; the draft keeps the default generation time.</param>
    public static (TravelDocument Document, DocumentRevision Revision) CreateApproved(DateTimeOffset approvedAt)
    {
        var document = Create();
        var revision = document.Latest();
        _ = document.Approved(revision.Id, approvedAt);
        return (document, revision);
    }

    /// <summary>Creates an audit context of a synthetic staff member.</summary>
    public static DocumentAuditContext AuditContext() =>
        DocumentAuditContext.Create("synthetic-staff", Guid.CreateVersion7().ToString("N")).Value;
}
