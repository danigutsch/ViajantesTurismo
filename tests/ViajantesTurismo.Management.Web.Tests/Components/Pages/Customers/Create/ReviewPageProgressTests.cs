using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Customers.Create;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Create;

[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[TestScope(TestScope.Component)]
public sealed class ReviewPageProgressTests : BunitContext
{
    private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly FakeCustomersApiClient _fakeCustomersApi = new();
    private readonly CustomerCreationState _state = new();

    public ReviewPageProgressTests()
    {
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(new RecordingUiFailureReporter());
        Services.AddSingleton(_state);
        Services.AddSingleton(HeldApi.Create<ICustomersApiClient>(_fakeCustomersApi, _gate.Task));
    }

    [Fact]
    public async Task The_create_button_shows_progress_and_is_disabled_while_the_customer_is_being_created()
    {
        // Arrange
        CustomerCreationStateTestHelper.SeedCompletedState(_state);
        var cut = Render<Review>();
        var submit = cut.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Contains("Create Customer", StringComparison.Ordinal));

        // Act
        var creating = submit.ClickAsync();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Creating Customer...", StringComparison.Ordinal));
        var disabledWhileCreating = cut.Find("button.btn-success").HasAttribute("disabled");
        var locationWhileCreating = this.GetNavigationManager().Uri;
        _gate.SetResult();
        await creating;

        // Assert
        disabledWhileCreating.ShouldBeTrue();
        locationWhileCreating.ShouldBe("http://localhost/");
        this.GetNavigationManager().Uri.ShouldStartWith("http://localhost/customers", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_create_click_after_the_wizard_was_reset_creates_nothing()
    {
        // Arrange
        _gate.SetResult();
        CustomerCreationStateTestHelper.SeedCompletedState(_state);
        var cut = Render<Review>();
        var submit = cut.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Contains("Create Customer", StringComparison.Ordinal));
        _state.Reset();

        // Act
        await submit.ClickAsync();

        // Assert
        this.GetNavigationManager().Uri.ShouldBe("http://localhost/");
        var page = await _fakeCustomersApi.GetCustomerPage(1, default, false, Xunit.TestContext.Current.CancellationToken);
        page.Value.ShouldNotBeNull().Total.ShouldBe(0);
    }
}
