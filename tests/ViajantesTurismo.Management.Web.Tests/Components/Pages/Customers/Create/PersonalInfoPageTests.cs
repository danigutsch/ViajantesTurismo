using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Customers.Create;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Create;

/// <summary>
/// Tests for the PersonalInfo wizard step page.
/// Validates that validation messages are shown only via inline ValidationMessage
/// components and NOT duplicated via a ValidationSummary.
/// </summary>
[TestScope(TestScope.Component)]
public sealed class PersonalInfoPageTests : BunitContext
{
    public PersonalInfoPageTests()
    {
        Services.AddSingleton<CustomerCreationState>();
    }

    [Fact]
    public async Task Submit_empty_form_shows_inline_errors_without_validation_summary()
    {
        // Arrange
        var cut = Render<PersonalInfo>();
        await cut.InvokeAsync(() => Task.CompletedTask);

        // Act
        var form = cut.Find("form");
        await form.SubmitAsync();

        // Assert
        var inlineMessages = cut.FindAll("div.validation-message");
        inlineMessages.ShouldNotBeEmpty();

        // WHY: a validation summary would duplicate the inline messages.
        var validationSummaries = cut.FindAll("ul.alert-danger");
        validationSummaries.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("firstName")]
    [InlineData("nationality")]
    public async Task An_invalid_control_is_described_by_its_error(string inputId)
    {
        // Arrange
        var cut = Render<PersonalInfo>();

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Find($"#{inputId}").GetAttribute("aria-describedby").ShouldBe($"{inputId}-error");
        cut.Find($"#{inputId}-error").TextContent.Trim().ShouldNotBeEmpty();
    }

    [Fact]
    public async Task Renders_all_required_personal_info_controls()
    {
        // Arrange
        var cut = Render<PersonalInfo>();
        await cut.InvokeAsync(() => Task.CompletedTask);

        // Assert
        cut.Find("input#firstName").ShouldNotBeNull();
        cut.Find("input#lastName").ShouldNotBeNull();
        cut.Find("input#birthDate").ShouldNotBeNull();
        cut.Find("select#gender").ShouldNotBeNull();
        cut.Find("label[for='nationality']").ShouldNotBeNull();
        cut.Find("#nationality").ShouldNotBeNull();
        cut.Find("input#occupation").ShouldNotBeNull();
    }
}
