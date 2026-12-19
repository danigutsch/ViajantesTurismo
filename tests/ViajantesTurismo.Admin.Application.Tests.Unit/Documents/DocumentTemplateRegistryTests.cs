using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentTemplateRegistryTests
{
    [Fact]
    public void The_built_in_registry_declares_the_approved_english_tour_service_contract()
    {
        // Act
        var template = DocumentTemplates.Registry.SelectCurrent(DocumentTemplates.TourServiceContractId).Value;

        // Assert
        template.ShouldBeSameAs(DocumentTemplates.TourServiceContract);
        template.Id.ShouldBe("tour-service-contract");
        template.Version.ShouldBe("1");
        template.Locale.ShouldBe("en");
        template.DocumentType.ShouldBe(DocumentType.BookingConfirmationContract);
        template.Audience.ShouldBe(DocumentAudience.Customer);
        template.ApprovalState.ShouldBe(DocumentTemplateApprovalState.Approved);
        template.FieldOrder.ShouldBe(
        [
            "booking-reference",
            "primary-traveler-name",
            "primary-traveler-bike-type",
            "companion-traveler-1-name",
            "companion-traveler-1-bike-type",
            "tour-name",
            "tour-dates",
            "included-services",
            "total-price",
            "payment-status",
            "greeting",
            "trip-note",
            "support-contact",
        ]);
    }

    [Fact]
    public void Version_selection_uses_the_highest_approved_version_and_ignores_draft_and_retired_versions()
    {
        // Arrange
        var registry = DocumentTemplateTestData.Registry(
            ("2", DocumentTemplateApprovalState.Approved),
            ("1", DocumentTemplateApprovalState.Retired),
            ("3", DocumentTemplateApprovalState.Draft),
            ("10", DocumentTemplateApprovalState.Retired));

        // Act
        var current = registry.SelectCurrent(DocumentTemplateTestData.TemplateId);

        // Assert
        current.Value.Version.ShouldBe("2");
        registry.IsCurrent(DocumentTemplateTestData.TemplateId, "2").ShouldBeTrue();
        registry.IsCurrent(DocumentTemplateTestData.TemplateId, "1").ShouldBeFalse();
        registry.IsCurrent(DocumentTemplateTestData.TemplateId, "3").ShouldBeFalse();
        registry.Find(DocumentTemplateTestData.TemplateId, "3").ShouldNotBeNull().IsApproved.ShouldBeFalse();
    }

    [Fact]
    public void Version_selection_compares_versions_numerically()
    {
        // Arrange
        var registry = DocumentTemplateTestData.Registry(
            ("9", DocumentTemplateApprovalState.Approved),
            ("10", DocumentTemplateApprovalState.Approved));

        // Act
        var current = registry.SelectCurrent(DocumentTemplateTestData.TemplateId);

        // Assert
        current.Value.Version.ShouldBe("10");
    }

    [Theory]
    [InlineData(DocumentTemplateApprovalState.Draft)]
    [InlineData(DocumentTemplateApprovalState.Retired)]
    public void A_template_without_an_approved_version_cannot_be_selected(DocumentTemplateApprovalState state)
    {
        // Arrange
        var registry = DocumentTemplateTestData.Registry(("1", state));

        // Act
        var current = registry.SelectCurrent(DocumentTemplateTestData.TemplateId);
        var unknown = registry.SelectCurrent("unknown-template");

        // Assert
        current.Status.ShouldBe(ResultStatus.Conflict);
        unknown.Status.ShouldBe(ResultStatus.Conflict);
        registry.IsCurrent(DocumentTemplateTestData.TemplateId, "1").ShouldBeFalse();
    }

    [Fact]
    public void A_registry_rejects_two_entries_with_the_same_identity()
    {
        // Act
        var result = DocumentTemplateRegistry.Create(
        [
            DocumentTemplateTestData.Template("1", DocumentTemplateApprovalState.Approved),
            DocumentTemplateTestData.Template("1", DocumentTemplateApprovalState.Draft),
        ]);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Theory]
    [InlineData("", "1", "en", "a")]
    [InlineData("template", "", "en", "a")]
    [InlineData("template", "v1", "en", "a")]
    [InlineData("template", "0", "en", "a")]
    [InlineData("template", "1", "pt_BR", "a")]
    [InlineData("template", "1", "en", "")]
    [InlineData("template", "1", "en", "a,a")]
    public void A_template_requires_an_identity_a_positive_integer_version_a_locale_and_a_distinct_field_order(
        string id, string version, string locale, string fieldOrder)
    {
        // Arrange
        ArgumentNullException.ThrowIfNull(fieldOrder);

        // Act
        var result = DocumentTemplate.Create(
            id,
            version,
            "test document",
            DocumentType.BookingConfirmationContract,
            DocumentAudience.Customer,
            locale,
            "Title",
            "Section",
            fieldOrder.Split(',', StringSplitOptions.RemoveEmptyEntries),
            DocumentTemplateApprovalState.Approved);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void Arranging_fields_follows_the_template_order_and_skips_absent_optional_fields()
    {
        // Arrange
        var template = DocumentTemplates.TourServiceContract;
        DocumentContentField[] fields =
        [
            DocumentTemplateTestData.Field("greeting"),
            DocumentTemplateTestData.Field("tour-name"),
            DocumentTemplateTestData.Field("booking-reference"),
        ];

        // Act
        var content = template.CreateContent(fields, TravelDocumentBuilder.Branding);

        // Assert
        content.Value.Sections[0].Fields.Select(field => field.Id).ShouldBe(["booking-reference", "tour-name", "greeting"]);
    }

    [Fact]
    public void Arranging_a_field_the_template_does_not_declare_is_rejected()
    {
        // Arrange
        var template = DocumentTemplates.TourServiceContract;

        // Act
        var content = template.CreateContent(
            [DocumentTemplateTestData.Field("booking-reference"), DocumentTemplateTestData.Field("customer-email")], TravelDocumentBuilder.Branding);

        // Assert
        content.Status.ShouldBe(ResultStatus.Invalid);
        content.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("Document field 'customer-email' is not declared by the template.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("en")]
    [InlineData("EN")]
    public void Locale_selection_uses_the_declared_locale_when_omitted_or_requested(string? requestedLocale)
    {
        // Act
        var result = DocumentTemplates.TourServiceContract.SelectLocale(requestedLocale);

        // Assert
        result.Value.ShouldBe("en");
    }

    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en-US")]
    [InlineData("es")]
    public void An_unavailable_locale_returns_a_validation_result_without_fallback(string requestedLocale)
    {
        // Act
        var result = DocumentTemplates.TourServiceContract.SelectLocale(requestedLocale);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        var errors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        errors.Keys.ShouldBe(["locale"]);
        errors["locale"].ShouldHaveSingleItem().ShouldBe(
            $"The tour service contract template is not available in locale '{requestedLocale}'.");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("<script>")]
    [InlineData("pt_BR")]
    [InlineData("-en")]
    [InlineData("en-")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void A_malformed_locale_is_rejected_without_echoing_it(string requestedLocale)
    {
        // Act
        var result = DocumentTemplates.TourServiceContract.SelectLocale(requestedLocale);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        var errors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        errors.Keys.ShouldBe(["locale"]);
        errors["locale"].ShouldHaveSingleItem().ShouldBe("locale must be a language tag of at most 35 letters, digits, or hyphens.");
    }

    [Fact]
    public void IsCurrent_accepts_only_the_registered_current_version_of_a_known_template()
    {
        // Act
        // Assert
        DocumentTemplates.Registry.IsCurrent(DocumentTemplates.TourServiceContractId, DocumentTemplates.TourServiceContractVersion).ShouldBeTrue();
        DocumentTemplates.Registry.IsCurrent(DocumentTemplates.TourServiceContractId, "0").ShouldBeFalse();
        DocumentTemplates.Registry.IsCurrent("unknown-template", "1").ShouldBeFalse();
    }

    [Theory]
    [InlineData("name")]
    [InlineData("type")]
    [InlineData("state")]
    public void A_template_requires_names_and_defined_metadata(string invalid)
    {
        // Act
        var result = DocumentTemplate.Create(
            "template",
            "1",
            invalid == "name" ? " " : "test document",
            invalid == "type" ? (DocumentType)99 : DocumentType.TourPresentation,
            DocumentAudience.Prospect,
            "en",
            "Title",
            "Section",
            ["field"],
            invalid == "state" ? (DocumentTemplateApprovalState)99 : DocumentTemplateApprovalState.Approved);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void Selecting_by_document_type_uses_the_highest_approved_template_of_that_type_only()
    {
        // Arrange
        var registry = DocumentTemplateTestData.Registry(("1", DocumentTemplateApprovalState.Approved));

        // Act
        var contract = registry.SelectCurrent(DocumentType.BookingConfirmationContract);
        var presentation = registry.SelectCurrent(DocumentType.TourPresentation);

        // Assert
        contract.Value.Version.ShouldBe("1");
        presentation.Status.ShouldBe(ResultStatus.Conflict);
        DocumentTemplates.Registry.SelectCurrent(DocumentType.TourPresentation).Value.ShouldBeSameAs(DocumentTemplates.TourPresentation);
    }
}
