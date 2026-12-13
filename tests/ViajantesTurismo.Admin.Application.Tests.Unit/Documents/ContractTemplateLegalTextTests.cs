using SharedKernel.DocumentRendering;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class ContractTemplateLegalTextTests
{
    // Pinned so that changing a registered clause fails here: changed legal text needs a new legal-text version and a
    // new template version, never an edit to a registered one.
    private const string PlaceholderClauseSetSha256 = "b73a91556c094073555dbc0d659ade2af37095ae4f5e2538818d00fceab9242d";

    [Fact]
    public void The_contract_template_version_carries_brazilian_english_placeholder_text_pending_counsel_review()
    {
        // Act
        var legalText = DocumentTemplates.TourServiceContract.LegalText.ShouldNotBeNull();

        // Assert
        legalText.Jurisdiction.ShouldBe("BR");
        legalText.Locale.ShouldBe("en");
        legalText.Version.ShouldBe(DocumentLegalTexts.TourServiceContractEnglishVersion);
        legalText.Version.ShouldBe("BR-en-placeholder-1");
        legalText.ApprovalState.ShouldBe(DocumentLegalTextApprovalState.PlaceholderPendingCounselReview);
        legalText.ReviewStatus.ShouldBe("Pending counsel review");
        legalText.Clauses.Select(clause => clause.Id).ShouldBe(
        [
            "booking-and-payment",
            "cancellation-and-refunds",
            "traveler-responsibilities",
            "liability",
            "personal-data",
            "governing-law",
        ]);
        legalText.Clauses.ShouldNotContain(clause => !clause.Text.StartsWith("Pending counsel review:", StringComparison.Ordinal));
    }

    [Fact]
    public void A_registered_legal_text_version_keeps_its_exact_clause_set()
    {
        // Act
        var legalText = DocumentTemplates.TourServiceContract.LegalText.ShouldNotBeNull();

        // Assert
        legalText.ClauseSetSha256.ShouldBe(PlaceholderClauseSetSha256);
    }

    [Fact]
    public void No_approved_contract_template_is_written_in_portuguese_so_a_portuguese_request_is_refused()
    {
        // Act
        var approvedContracts = DocumentTemplates.Registry.Templates
            .Where(template => template.IsApproved && template.DocumentType == DocumentType.BookingConfirmationContract)
            .ToList();
        var portuguese = DocumentTemplates.TourServiceContract.SelectLocale("pt-BR");

        // Assert
        approvedContracts.ShouldNotBeEmpty();
        approvedContracts.ShouldNotContain(template => template.LegalText == null || template.LegalText.Locale != "en");
        portuguese.Status.ShouldBe(ResultStatus.Invalid);
        portuguese.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["locale"]);
    }

    [Fact]
    public void Clause_fields_are_public_and_never_staff_editable_and_follow_the_clause_order()
    {
        // Arrange
        var legalText = DocumentTemplates.TourServiceContract.LegalText.ShouldNotBeNull();

        // Act
        var content = DocumentTemplates.TourServiceContract.CreateContent([TravelDocumentBuilder.Greeting("Dear customer")], TravelDocumentBuilder.Branding).Value;
        var fields = legalText.Clauses.Select(clause => content.FindField(clause.FieldId).ShouldNotBeNull()).ToList();

        // Assert
        legalText.Clauses.Select(clause => clause.FieldId).ShouldBe(legalText.Clauses.Select(clause => $"legal-clause-{clause.Id}"));
        var terms = content.Sections.ShouldHaveSingleItem(section => section.Fields.Contains(fields[0]));
        terms.Fields.SequenceEqual(fields).ShouldBeTrue();
        fields.Select(field => field.Label).ShouldBe(legalText.Clauses.Select(clause => clause.Heading));
        fields.Select(field => field.Value).ShouldBe(legalText.Clauses.Select(clause => clause.Text));
        fields.ShouldNotContain(field => field.IsEditable || field.PrivacyClassification != DocumentPrivacyClassification.Public);
    }

    [Fact]
    public void A_contract_template_without_legal_text_refuses_clause_generation_with_a_validation_result()
    {
        // Arrange
        var template = DocumentTemplateTestData.Template("1", DocumentTemplateApprovalState.Approved, legalText: null);

        // Act
        var result = template.CreateContent([TravelDocumentBuilder.Greeting("Dear customer")], TravelDocumentBuilder.Branding);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        var error = result.ErrorDetails.ShouldNotBeNull();
        error.ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["legalText"]);
        error.Detail.ShouldBe("No approved legal text exists for the tour service contract in locale 'en'.");
    }

    [Fact]
    public void A_contract_template_whose_legal_text_is_not_approved_refuses_clause_generation_for_its_jurisdiction_and_locale()
    {
        // Arrange
        var pending = DocumentLegalTextTestData.Create(approvalState: DocumentLegalTextApprovalState.NotApproved).Value;
        var template = DocumentTemplateTestData.Template("1", DocumentTemplateApprovalState.Approved, pending);

        // Act
        var result = template.CreateContent([TravelDocumentBuilder.Greeting("Dear customer")], TravelDocumentBuilder.Branding);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(
            "No approved legal text exists for the tour service contract in jurisdiction 'BR' and locale 'en'.");
    }

    [Fact]
    public void A_template_rejects_legal_text_in_another_locale_or_a_clause_that_reuses_a_declared_field()
    {
        // Arrange
        var portuguese = DocumentLegalTextTestData.Create(locale: "pt-BR").Value;
        var colliding = DocumentLegalTextTestData.Create(clauses: [DocumentLegalTextTestData.Clause("one")]).Value;

        // Act
        var otherLocale = DocumentTemplate.Create(
            "contract", "1", "contract", DocumentType.BookingConfirmationContract, DocumentAudience.Customer, "en",
            "Title", "Heading", ["booking-reference"], DocumentTemplateApprovalState.Approved, portuguese);
        var reusedField = DocumentTemplate.Create(
            "contract", "1", "contract", DocumentType.BookingConfirmationContract, DocumentAudience.Customer, "en",
            "Title", "Heading", ["legal-clause-one"], DocumentTemplateApprovalState.Approved, colliding);

        // Assert
        otherLocale.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["templateLegalText"]);
        reusedField.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["templateLegalText"]);
    }
}
