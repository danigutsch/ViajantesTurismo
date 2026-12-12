using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Documents;
using AdminContractConstants = ViajantesTurismo.Admin.Contracts.Application.ContractConstants;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class HoldPresentationTests : BunitContext
{
    [Theory]
    [InlineData(true, true, 30, "Released", "bi-unlock")]
    [InlineData(false, true, -1, "Active, review overdue", "bi-exclamation-triangle")]
    [InlineData(false, true, 30, "Active", "bi-lock")]
    [InlineData(false, false, 30, "Not restraining", "bi-dash-circle")]
    public void A_hold_status_is_named_in_text_and_icon(bool released, bool restraining, int reviewDueInDays, string text, string icon)
    {
        // Arrange
        var hold = DocumentHoldTestData.Create(released: released, reviewDueAt: TimeProvider.System.GetUtcNow().AddDays(reviewDueInDays)) with
        {
            IsRestraining = restraining
        };

        // Act
        var cut = Render<HoldStatusBadge>(parameters => parameters.Add(badge => badge.Hold, hold));

        // Assert
        cut.Find("span.badge").TextContent.Trim().ShouldBe(text);
        cut.Find("span.badge i").ClassList.ShouldContain(icon);
    }

    [Theory]
    [InlineData(0, "Purpose code is required.")]
    [InlineData(AdminContractConstants.MaxDocumentHoldCodeLength, null)]
    public void A_hold_code_within_the_length_limit_only_needs_content(int length, string? expected)
    {
        // Arrange
        var code = new string('A', length);

        // Act
        var message = HoldCodeValidation.Validate(code, "Purpose code");

        // Assert
        message.ShouldBe(expected);
    }

    [Fact]
    public void A_hold_code_over_the_length_limit_is_rejected()
    {
        // Arrange
        var code = new string('A', AdminContractConstants.MaxDocumentHoldCodeLength + 1);

        // Act
        var message = HoldCodeValidation.Validate(code, "Purpose code");

        // Assert
        message.ShouldBe($"Purpose code must be at most {AdminContractConstants.MaxDocumentHoldCodeLength} characters.");
    }

    [Fact]
    public void A_hold_code_with_free_text_is_rejected()
    {
        // Arrange
        const string code = "jane doe";

        // Act
        var message = HoldCodeValidation.Validate(code, "Authority reference");

        // Assert
        message.ShouldBe("Authority reference may contain only letters, digits and . _ : -");
    }
}
