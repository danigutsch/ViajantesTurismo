using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Protects what a travel document must know about its source, audience and branding when it is generated.</summary>
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class TravelDocumentCreationTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 11, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_new_document_belongs_to_its_booking_and_holds_one_generated_draft()
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        var bookingId = Guid.CreateVersion7();
        var context = DocumentAuditTestData.CreateContext();

        // Act
        var document = TravelDocument.Create(
            documentId, DocumentType.PartnerBriefing, DocumentAudience.Partner, TravelDocumentBuilder.Draft(bookingId), Now, context).Value;

        // Assert
        (document.Id, document.BookingId, document.TourId, document.Type, document.Audience, document.Version)
            .ShouldBe((documentId, bookingId, null, DocumentType.PartnerBriefing, DocumentAudience.Partner, 0));
        var revision = document.Lineage.Revisions.ShouldHaveSingleItem();
        revision.Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
        revision.RetentionExpiresAt.ShouldBe(Now.AddDays(DocumentLimits.DraftRetentionDays));
        var facts = document.Revisions.ShouldHaveSingleItem();
        (facts.Id, facts.DocumentId, facts.BrandingSourceRevision, facts.RequiresManualReview).ShouldBe((revision.Id, documentId, 1, false));
        facts.ManualReviewReasons.ShouldBe(DocumentManualReviewReasons.None);
        var audit = document.Lineage.PendingAuditEntries.ShouldHaveSingleItem();
        (audit.RevisionId, audit.Operation, audit.ActorPseudonym, audit.CorrelationId)
            .ShouldBe((revision.Id, DocumentLifecycleOperation.Generate, context.ActorId, context.CorrelationId));
    }

    [Fact]
    public void A_tour_presentation_belongs_to_its_tour_and_names_no_booking()
    {
        // Arrange
        var tourId = Guid.CreateVersion7();

        // Act
        var document = TravelDocumentTestData.CreateForTour(tourId);

        // Assert
        document.Value.TourId.ShouldBe(tourId);
        document.Value.BookingId.ShouldBeNull();
    }

    [Fact]
    public void A_document_needs_an_identity_and_a_source()
    {
        // Act
        var withoutIdentity = TravelDocumentTestData.Create(id: Guid.Empty);
        var withoutBooking = TravelDocumentTestData.Create(draft: TravelDocumentBuilder.Draft(Guid.Empty));
        var withoutTour = TravelDocumentTestData.CreateForTour(Guid.Empty);

        // Assert
        withoutIdentity.Status.ShouldBe(ResultStatus.Invalid);
        withoutBooking.Status.ShouldBe(ResultStatus.Invalid);
        withoutTour.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void A_document_needs_a_known_type_and_audience()
    {
        // Act
        var unknownType = TravelDocumentTestData.Create(type: (DocumentType)99);
        var unknownAudience = TravelDocumentTestData.Create(audience: (DocumentAudience)99);

        // Assert
        unknownType.ShouldBeInvalid("documentType");
        unknownAudience.ShouldBeInvalid("documentAudience");
    }

    [Theory]
    [InlineData(DocumentType.PaymentInstructions, true)]
    [InlineData(DocumentType.BookingConfirmationContract, false)]
    public void Only_payment_instructions_require_the_payment_instruction_workflow(DocumentType type, bool expected)
    {
        // Act
        var document = TravelDocumentBuilder.Create(type: type);

        // Assert
        document.RequiresPaymentInstructionWorkflow.ShouldBe(expected);
    }

    [Theory]
    [InlineData("brandingVersion", DocumentLimits.MaxBrandingVersionLength)]
    [InlineData("brandingName", DocumentLimits.MaxBrandingNameLength)]
    [InlineData("brandingPrimaryColor", DocumentLimits.MaxBrandingTokenLength)]
    [InlineData("brandingAccentColor", DocumentLimits.MaxBrandingTokenLength)]
    [InlineData("brandingBackgroundColor", DocumentLimits.MaxBrandingTokenLength)]
    [InlineData("brandingTextColor", DocumentLimits.MaxBrandingTokenLength)]
    [InlineData("brandingHeadingFontFamily", DocumentLimits.MaxBrandingTokenLength)]
    [InlineData("brandingBodyFontFamily", DocumentLimits.MaxBrandingTokenLength)]
    [InlineData("brandingFooterText", DocumentLimits.MaxBrandingTokenLength)]
    public void Every_branding_value_is_required_and_bounded(string field, int maxLength)
    {
        // Act
        var blank = TravelDocumentTestData.Create(draft: TravelDocumentTestData.DraftWith(TravelDocumentTestData.BrandingWith(field, " ")));
        var longest = TravelDocumentTestData.Create(draft: TravelDocumentTestData.DraftWith(TravelDocumentTestData.BrandingWith(field, new string('b', maxLength))));
        var tooLong = TravelDocumentTestData.Create(draft: TravelDocumentTestData.DraftWith(TravelDocumentTestData.BrandingWith(field, new string('b', maxLength + 1))));

        // Assert
        blank.ShouldBeInvalid(field);
        longest.IsSuccess.ShouldBeTrue();
        tooLong.ShouldBeInvalid(field);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_document_needs_the_branding_it_was_generated_with(long sourceRevision)
    {
        // Arrange
        var draft = TravelDocumentBuilder.Draft(Guid.CreateVersion7());
        var withoutBranding = new DocumentContent("en", "Contract", TravelDocumentBuilder.Content().Sections, branding: null);

        // Act
        var unspecifiedRevision = TravelDocumentTestData.Create(draft: draft with
        {
            BrandingSourceRevision = sourceRevision
        });
        var missingBranding = TravelDocumentTestData.Create(draft: draft with
        {
            Content = withoutBranding
        });

        // Assert
        unspecifiedRevision.ShouldBeInvalid("brandingSourceRevision");
        missingBranding.ShouldBeInvalid("branding");
    }

    [Theory]
    [InlineData("http://example.test/logo.svg")]
    [InlineData("https://viewer@example.test/logo.svg")]
    [InlineData("//example.test/logo.svg")]
    [InlineData("/\\evil.test/logo.svg")]
    [InlineData("/logo.svg")]
    [InlineData("https://cdn.example.test/logo.png")]
    [InlineData("data:image/svg+xml;base64,PHN2Zy8+")]
    [InlineData("data:image/webp;base64,AAAA")]
    public void Only_an_embedded_raster_logo_is_accepted(string logo)
    {
        // Arrange
        var unsafeLogo = TravelDocumentTestData.DraftWith(TravelDocumentBuilder.Branding with
        {
            LogoUri = new Uri(logo, UriKind.RelativeOrAbsolute)
        });
        var document = TravelDocumentBuilder.Create();

        // Act
        var created = TravelDocumentTestData.Create(draft: unsafeLogo);
        var regenerated = document.Regenerate(document.Latest().Id, unsafeLogo, Now, DocumentAuditTestData.CreateContext());

        // Assert
        created.ShouldBeInvalid("brandingLogoUri");
        regenerated.Status.ShouldBe(ResultStatus.Invalid);
        document.Lineage.Revisions.ShouldHaveSingleItem();
    }

    [Fact]
    public void A_logo_is_optional_and_bounded()
    {
        // Arrange
        var oversized = new Uri($"data:image/webp;base64,{new string('A', DocumentLimits.MaxBrandingLogoUriLength)}", UriKind.Absolute);

        // Act
        var withoutLogo = TravelDocumentTestData.Create(draft: TravelDocumentTestData.DraftWith(TravelDocumentBuilder.Branding with
        {
            LogoUri = null
        }));
        var withOversizedLogo = TravelDocumentTestData.Create(draft: TravelDocumentTestData.DraftWith(TravelDocumentBuilder.Branding with
        {
            LogoUri = oversized
        }));

        // Assert
        withoutLogo.IsSuccess.ShouldBeTrue();
        withOversizedLogo.ShouldBeInvalid("brandingLogoUri");
    }

    [Fact]
    public void A_generated_value_may_be_longer_than_a_staff_value()
    {
        // Arrange
        var value = new string('x', DocumentLimits.MaxStaffOverrideLength + 1);

        // Act
        var document = TravelDocumentTestData.Create(draft: TravelDocumentBuilder.Draft(
            Guid.CreateVersion7(), content: TravelDocumentBuilder.Content([TravelDocumentBuilder.Reference(value)])));

        // Assert
        document.Value.Latest().Content.FindField("booking-reference").ShouldNotBeNull().RenderedValue.ShouldBe(value);
    }

    [Fact]
    public void A_stored_document_takes_only_its_own_lineage()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var other = TravelDocumentBuilder.Create();

        // Act
        Action attachOther = () => document.Attach(other.Lineage, 1);
        Action attachUnstored = () => document.Attach(document.Lineage, 0);
        document.Attach(document.Lineage, 4);

        // Assert
        attachOther.ShouldThrow<ArgumentException>();
        attachUnstored.ShouldThrow<ArgumentOutOfRangeException>();
        document.Version.ShouldBe(4);
    }
}
