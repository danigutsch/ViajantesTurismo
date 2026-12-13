using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Customers;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class DetailsPageNotFoundTests : BunitContext
{
    public DetailsPageNotFoundTests()
    {
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<ICustomersApiClient>(new FakeCustomersApiClient());
        Services.AddSingleton<IBookingsApiClient>(new FakeBookingsApiClient());
        Services.AddSingleton<IToursApiClient>(new FakeToursApiClient());
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(new RecordingUiFailureReporter());
    }

    [Fact]
    public void An_unknown_customer_is_reported_as_not_found_with_a_way_back()
    {
        // Arrange
        var unknownCustomer = Guid.NewGuid();

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, unknownCustomer));

        // Assert
        cut.WaitForAssertion(() => cut.Find("[role='alert']").TextContent.Trim().ShouldBe("Customer not found."));
        cut.Find("a.btn-secondary").GetAttribute("href").ShouldBe("/customers");
        cut.FindAll("button").ShouldBeEmpty();
    }
}
