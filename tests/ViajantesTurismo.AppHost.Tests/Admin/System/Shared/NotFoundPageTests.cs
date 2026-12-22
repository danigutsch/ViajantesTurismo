using SharedKernel.Testing;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Bases;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Fixtures;
namespace ViajantesTurismo.AppHost.Tests.Admin.System.Shared;

[TestScope(TestScope.System)]
public class NotFoundPageTests(AspireSystemTestFixture fixture) : AspireSystemTestBase<AspireSystemTestFixture>(fixture)
{
    [Fact]
    public async Task Not_found_pages_hide_action_links_and_show_consistent_layout()
    {
        // Arrange
        var randomGuid = Guid.NewGuid().ToString();

        // Act
        await NavigateTo($"/tours/{randomGuid}");

        // Assert
        await NotFoundPageTestHelpers.ShouldShowNotFoundWithoutAction(Page, "Tour not found.", "Back to Tours", "Edit Tour");

        // Act
        await NavigateTo($"/edittour/{randomGuid}");

        // Assert
        await NotFoundPageTestHelpers.ShouldShowNotFound(Page, "Tour not found.", "Back to Tours");

        // Act
        await NavigateTo($"/customers/{randomGuid}");

        // Assert
        await NotFoundPageTestHelpers.ShouldShowNotFoundWithoutAction(Page, "Customer not found.", "Back to Customers", "Edit Customer");

        // Act
        await NavigateTo($"/customers/{randomGuid}/edit");

        // Assert
        await NotFoundPageTestHelpers.ShouldShowNotFound(Page, "Customer not found.", "Back to Customers");

        // Act
        await NavigateTo($"/bookings/{randomGuid}");

        // Assert
        await NotFoundPageTestHelpers.ShouldShowNotFoundWithoutAction(Page, "Booking not found.", "Back to List", "Edit Booking");

        // Act
        await NavigateTo($"/bookings/{randomGuid}/edit");

        // Assert
        await NotFoundPageTestHelpers.ShouldShowNotFound(Page, "Booking not found.", "Back to Bookings");

        // Act
        await NavigateTo($"/tours/{randomGuid}");

        // Assert
        await Expect(Page.Locator("[role='alert']")).ToBeVisibleAsync();
    }
}
