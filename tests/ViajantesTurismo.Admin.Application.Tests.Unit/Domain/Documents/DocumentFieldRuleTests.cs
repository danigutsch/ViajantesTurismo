using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Documents;

/// <summary>Protects the identification, classification and staff-override rules of a document field.</summary>
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentFieldRuleTests
{
    [Theory]
    [InlineData("blank-identifier", "fieldId")]
    [InlineData("overlong-identifier", "fieldId")]
    [InlineData("blank-label", "label")]
    [InlineData("overlong-label", "label")]
    [InlineData("undefined-classification", "privacyClassification")]
    [InlineData("unclassified", "fields")]
    [InlineData("secret", "fields")]
    public void A_field_needs_a_bounded_identifier_and_label_and_a_renderable_privacy_classification(string invalid, string expectedField)
    {
        // Arrange
        var fieldId = invalid switch
        {
            "blank-identifier" => " ",
            "overlong-identifier" => new string('f', DocumentLimits.MaxFieldIdLength + 1),
            _ => "customer.name"
        };
        var label = invalid switch
        {
            "blank-label" => " ",
            "overlong-label" => new string('l', DocumentLimits.MaxFieldLabelLength + 1),
            _ => "Customer name"
        };
        var classification = invalid switch
        {
            "undefined-classification" => (DocumentPrivacyClassification)999,
            "unclassified" => DocumentPrivacyClassification.Unclassified,
            "secret" => DocumentPrivacyClassification.Secret,
            _ => DocumentPrivacyClassification.PersonalData
        };

        // Act
        var result = DocumentField.Create(fieldId, label, "Ana", classification, true);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([expectedField]);
    }

    [Fact]
    public void A_staff_override_replaces_the_rendered_value_of_an_editable_field_within_the_length_limit()
    {
        // Arrange
        var field = DocumentField.Create("customer.name", "Customer name", "Ana", DocumentPrivacyClassification.PersonalData, true).Value;
        var longest = new string('v', DocumentLimits.MaxStaffOverrideLength);

        // Act
        var tooLong = field.SetStaffOverride(longest + "v");
        var renderedAfterRejection = field.RenderedValue;
        var accepted = field.SetStaffOverride(longest);

        // Assert
        tooLong.Status.ShouldBe(ResultStatus.Invalid);
        tooLong.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["value"]);
        renderedAfterRejection.ShouldBe("Ana");
        accepted.IsSuccess.ShouldBeTrue();
        field.RenderedValue.ShouldBe(longest);
        field.Value.ShouldBe("Ana");
    }

    [Fact]
    public void A_field_that_is_not_editable_refuses_a_staff_override()
    {
        // Arrange
        var field = DocumentField.Create("tour.name", "Tour", "Douro", DocumentPrivacyClassification.Public, false).Value;

        // Act
        var result = field.SetStaffOverride("Minho");

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        field.StaffOverride.ShouldBeNull();
        field.RenderedValue.ShouldBe("Douro");
    }

    [Theory]
    [InlineData("Ana", true, "Ana Maria")]
    [InlineData("Anna", true, "Anna")]
    [InlineData("Ana", false, "Ana")]
    public void A_regenerated_field_keeps_the_staff_override_only_while_its_source_value_is_unchanged_and_still_editable(
        string regeneratedValue, bool stillEditable, string expectedRendering)
    {
        // Arrange
        var previous = DocumentField.Create("customer.name", "Customer name", "Ana", DocumentPrivacyClassification.PersonalData, true).Value;
        previous.SetStaffOverride("Ana Maria").IsSuccess.ShouldBeTrue();
        var regenerated = DocumentField.Create("customer.name", "Customer name", regeneratedValue, DocumentPrivacyClassification.PersonalData, stillEditable).Value;

        // Act
        var owned = regenerated.CopyForOwnership(3, previous);

        // Assert
        owned.RenderedValue.ShouldBe(expectedRendering);
        owned.SortOrder.ShouldBe(3);
        owned.FieldId.ShouldBe("customer.name");
        regenerated.StaffOverride.ShouldBeNull();
    }
}
