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
    private readonly FakeCustomersApiClient _fakeCustomersApi = new();

    public EditPageFlowTests()
    {
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<ICustomersApiClient>(_fakeCustomersApi);
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(new RecordingUiFailureReporter());
    }

    [Fact]
    public async Task After_cancelling_the_redirect_the_details_button_opens_the_customer()
    {
        // Arrange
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
