using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Customers.Create;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Create;

[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[TestScope(TestScope.Component)]
public sealed class ReviewPageNavigationTests : BunitContext
{
    private readonly CustomerCreationState state = new();

    public ReviewPageNavigationTests()
    {
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(new RecordingUiFailureReporter());
        Services.AddSingleton(state);
        Services.AddSingleton<ICustomersApiClient>(new FakeCustomersApiClient());
    }

    [Theory]
    [InlineData(0, "customers/create/personal-info")]
    [InlineData(1, "customers/create/identification")]
    [InlineData(2, "customers/create/contact")]
    [InlineData(3, "customers/create/address")]
    [InlineData(4, "customers/create/physical")]
    [InlineData(5, "customers/create/accommodation")]
    [InlineData(6, "customers/create/emergency-contact")]
    [InlineData(7, "customers/create/medical")]
    public async Task Each_reviewed_section_can_be_reopened_for_editing(int section, string expectedPath)
    {
        // Arrange
        CustomerCreationStateTestHelper.SeedCompletedState(state);
        var navigation = this.GetNavigationManager();
        var cut = Render<Review>();
        var editButtons = cut.FindAll("button.btn-link").Where(button => button.TextContent.Trim() == "Edit").ToArray();

        // Act
        await editButtons[section].ClickAsync();

        // Assert
        editButtons.Length.ShouldBe(8);
        navigation.ToBaseRelativePath(navigation.Uri).ShouldBe(expectedPath);
    }

    [Fact]
    public async Task An_incomplete_review_sends_the_user_back_to_the_first_step()
    {
        // Arrange
        var navigation = this.GetNavigationManager();
        var cut = Render<Review>();
        var createButtons = cut.FindAll("button").Count(button => button.TextContent.Contains("Create Customer", StringComparison.Ordinal));

        // Act
        await cut.Find("button.btn-primary").ClickAsync();

        // Assert
        createButtons.ShouldBe(0);
        cut.Markup.ShouldContain("Please complete all steps before submitting.", StringComparison.Ordinal);
        navigation.ToBaseRelativePath(navigation.Uri).ShouldBe("customers/create/personal-info");
    }
}
