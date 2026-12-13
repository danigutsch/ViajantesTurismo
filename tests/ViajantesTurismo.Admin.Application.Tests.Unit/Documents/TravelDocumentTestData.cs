using SharedKernel.DocumentRendering;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Creates travel documents from parts that may be invalid, and returns the result of the domain.</summary>
internal static class TravelDocumentTestData
{
    /// <summary>Creates a document from the given parts, or from valid defaults.</summary>
    public static Result<TravelDocument> Create(
        Guid? id = null,
        DocumentType type = DocumentType.BookingConfirmationContract,
        DocumentAudience audience = DocumentAudience.Customer,
        TravelDocumentDraft? draft = null) =>
        TravelDocument.Create(
            id ?? Guid.CreateVersion7(),
            type,
            audience,
            draft ?? TravelDocumentBuilder.Draft(Guid.CreateVersion7()),
            DateTimeOffset.UnixEpoch,
            DocumentAuditTestData.CreateContext());

    /// <summary>Creates a tour presentation, which names no traveler.</summary>
    public static Result<TravelDocument> CreateForTour(Guid tourId) => Create(
        type: DocumentType.TourPresentation,
        audience: DocumentAudience.Prospect,
        draft: TravelDocumentBuilder.Draft(tourId) with
        {
            TravelerCustomerIds = []
        });

    /// <summary>Creates a valid draft that captured the given branding.</summary>
    public static TravelDocumentDraft DraftWith(DocumentBrandingSnapshot branding) =>
        TravelDocumentBuilder.Draft(Guid.CreateVersion7(), content: TravelDocumentBuilder.Content(branding: branding));

    /// <summary>Creates a valid branding in which one named token has the given value.</summary>
    public static DocumentBrandingSnapshot BrandingWith(string field, string value) => field switch
    {
        "brandingVersion" => TravelDocumentBuilder.Branding with { Version = value },
        "brandingName" => TravelDocumentBuilder.Branding with { BrandName = value },
        "brandingPrimaryColor" => TravelDocumentBuilder.Branding with { PrimaryColor = value },
        "brandingAccentColor" => TravelDocumentBuilder.Branding with { AccentColor = value },
        "brandingBackgroundColor" => TravelDocumentBuilder.Branding with { BackgroundColor = value },
        "brandingTextColor" => TravelDocumentBuilder.Branding with { TextColor = value },
        "brandingHeadingFontFamily" => TravelDocumentBuilder.Branding with { HeadingFontFamily = value },
        "brandingBodyFontFamily" => TravelDocumentBuilder.Branding with { BodyFontFamily = value },
        _ => TravelDocumentBuilder.Branding with { FooterText = value },
    };

    /// <summary>Creates a document of the type that was generated for the given travelers.</summary>
    public static Result<TravelDocument> CreateFor(IReadOnlyList<Guid> travelers, DocumentType type)
    {
        var draft = TravelDocumentBuilder.Draft(Guid.CreateVersion7()) with
        {
            TravelerCustomerIds = travelers
        };
        return Create(type: type, draft: draft);
    }
}
