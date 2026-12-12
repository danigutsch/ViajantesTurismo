using Microsoft.AspNetCore.Components.Web;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Customers;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class EditPageFlowTests : BunitContext
{
    private readonly TaskCompletionSource _countriesGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly FakeCustomersApiClient _fakeCustomersApi = new();

    public EditPageFlowTests()
    {
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<ICustomersApiClient>(_fakeCustomersApi);
        Services.AddSingleton(HeldApi.Create<ICountryService>(new FakeCountryService(), _countriesGate.Task));
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(new RecordingUiFailureReporter());
    }

    [Fact]
    public void The_page_keeps_loading_until_the_country_list_arrives()
    {
        // Arrange
        var customer = BuildCustomerDetailsDto();
        _fakeCustomersApi.AddCustomerDetails(customer);

        // Act
        var cut = Render<Edit>(parameters => parameters.Add(page => page.Id, customer.Id));
        var whileLoading = cut.Markup;
        var formsWhileLoading = cut.FindAll("form").Count;
        _countriesGate.SetResult();

        // Assert
        whileLoading.ShouldContain("Loading...", StringComparison.Ordinal);
        formsWhileLoading.ShouldBe(0);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Update Customer", StringComparison.Ordinal));
        cut.Markup.ShouldNotContain("Loading...", StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("Loading countries...", StringComparison.Ordinal);
    }

    [Fact]
    public async Task After_cancelling_the_redirect_the_details_button_opens_the_customer()
    {
        // Arrange
        _countriesGate.SetResult();
        var customer = BuildCustomerDetailsDto();
        _fakeCustomersApi.AddCustomerDetails(customer);
        var cut = Render<Edit>(parameters => parameters.Add(page => page.Id, customer.Id));
        await cut.WaitForStateAsync(() => cut.Markup.Contains("Update Customer", StringComparison.Ordinal));
        var saving = cut.Find("button[type='submit']").ClickAsync(new MouseEventArgs());
        await cut.WaitForStateAsync(() => cut.Markup.Contains("Redirecting to details page", StringComparison.Ordinal));
        await cut.Find(".alert.alert-info button").ClickAsync(new MouseEventArgs());
        await saving;
        var locationAfterCancel = this.GetNavigationManager().Uri;

        // Act
        await cut.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Go to Details").ClickAsync(new MouseEventArgs());

        // Assert
        locationAfterCancel.EndsWith($"/customers/{customer.Id}", StringComparison.Ordinal).ShouldBeFalse();
        this.GetNavigationManager().Uri.ShouldEndWith($"/customers/{customer.Id}", StringComparison.Ordinal);
    }
}
