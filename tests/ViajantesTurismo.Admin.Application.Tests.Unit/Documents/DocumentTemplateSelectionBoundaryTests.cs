using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentTemplateSelectionBoundaryTests
{
    [Fact]
    public void The_current_template_of_a_document_type_is_its_highest_approved_version_and_other_types_have_none()
    {
        // Arrange
        var registry = DocumentTemplateTestData.Registry(
            ("1", DocumentTemplateApprovalState.Approved),
            ("2", DocumentTemplateApprovalState.Approved),
            ("3", DocumentTemplateApprovalState.Retired));

        // Act
        var contract = registry.SelectCurrent(DocumentType.BookingConfirmationContract);
        var presentation = registry.SelectCurrent(DocumentType.TourPresentation);

        // Assert
        contract.Value.Version.ShouldBe("2");
        presentation.ShouldBe(DocumentErrors.TemplateNotApproved().ConvertError<DocumentTemplate>());
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("overlong")]
    public void A_template_cannot_order_a_blank_or_overlong_field(string field)
    {
        // Arrange
        var fieldId = field == "overlong" ? new string('f', DocumentLimits.MaxFieldIdLength + 1) : field;

        // Act
        var result = DocumentTemplate.Create(
            DocumentTemplateTestData.TemplateId, "1", "tour service contract", DocumentType.BookingConfirmationContract, DocumentAudience.Customer, "en",
            "Tour service contract", "Contract details", ["booking-reference", fieldId], DocumentTemplateApprovalState.Approved, null);

        // Assert
        result.ShouldBe(DocumentErrors.InvalidValue("templateFieldOrder").ConvertError<DocumentTemplate>());
    }
}
