using SharedKernel.Testing;
using Microsoft.Playwright;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Bases;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Fixtures;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Helpers;
using SharedKernel.Testing.Playwright;
using System.Globalization;

namespace ViajantesTurismo.AppHost.Tests.Admin.System.Tours;

[TestScope(TestScope.System)]
public class TourTests(AspireSystemTestFixture fixture) : AspireSystemTestBase<AspireSystemTestFixture>(fixture)
{
    [Fact]
    public async Task Can_create_view_and_edit_tour()
    {
        // Arrange
        var uid = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var identifier = $"E2E{uid}";
        var initialName = $"E2E Test Tour {uid}";
        var updatedName = $"E2E Updated Tour {uid}";

        // Act
        await NavigateTo("/addtour");
        await Page.ShouldHaveTitle("Add Tour");

        await Page.Locator("#identifier").FillAndExpectValue(identifier);
        await Page.Locator("#name").FillAndExpectValue(initialName);

        var startDate = TimeProvider.System.GetUtcNow().UtcDateTime.AddDays(30).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var endDate = TimeProvider.System.GetUtcNow().UtcDateTime.AddDays(37).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        await Page.Locator("#startDate").FillAndExpectValue(startDate);
        await Page.Locator("#endDate").FillAndExpectValue(endDate);

        await Page.SelectOptionAsync("#currency", "EUR");
        await Page.Locator("#price").FillAndExpectValue("1200");
        await Page.Locator("#singleRoom").FillAndExpectValue("250");
        await Page.Locator("#regularBike").FillAndExpectValue("80");
        await Page.Locator("#eBike").FillAndExpectValue("150");
        await Page.Locator("#services").FillAndExpectValue("Hotel\nBreakfast\nGuided Tour");
        await Page.Locator("#minCustomers").FillAndExpectValue("3");
        await Page.Locator("#maxCustomers").FillAndExpectValue("12");

        await Page.GetButton("Create Tour").ClickAsync();

        // Assert
        var successAlert = Page.Locator(".alert-success");
        await Expect(successAlert).ToBeVisibleAsync();
        await Expect(successAlert).ToContainTextAsync("Tour created successfully!");

        // Act
        await successAlert.GetByRole(AriaRole.Link, new LocatorGetByRoleOptions { Name = "View Tour Details" }).ClickAsync();
        await Page.ShouldHaveTitle("Tour Details");

        // Assert
        await Expect(Page.GetByText(identifier)).ToBeVisibleAsync();
        await Expect(Page.GetHeading(initialName)).ToBeVisibleAsync();
        await Expect(Page.GetByText("Hotel")).ToBeVisibleAsync();
        await Expect(Page.GetByText("Breakfast")).ToBeVisibleAsync();
        await Expect(Page.GetByText("Guided Tour")).ToBeVisibleAsync();

        var detailUrl = Page.Url;
        var detailUrlSegments = detailUrl.Split('/');
        var tourId = detailUrlSegments[^1];

        // Act
        await NavigateTo($"/edittour/{tourId}");
        await Page.ShouldHaveTitle("Edit Tour");

        await Page.Locator("#name").FillAndExpectValue("");
        await Page.Locator("#name").FillAndExpectValue(updatedName);

        await Page.Locator("#services").FillAndExpectValue("Hotel\nBreakfast\nGuided Tour\nBike Rental");

        await Page.GetButton("Update Tour").ClickAsync();

        var editSuccess = Page.Locator(".alert-success");
        await Expect(editSuccess).ToBeVisibleAsync();
        await Expect(editSuccess).ToContainTextAsync("Tour updated successfully!");

        await Page.CancelTimedRedirect();

        // Assert
        await NavigateTo($"/tours/{tourId}");
        await Page.ShouldHaveTitle("Tour Details");
        await Expect(Page.GetHeading(updatedName)).ToBeVisibleAsync();
        await Expect(Page.GetByText("Bike Rental")).ToBeVisibleAsync();

        await Page.ReloadAsync();
        await Page.ShouldHaveTitle("Tour Details");
        await Expect(Page.GetHeading(updatedName)).ToBeVisibleAsync();
        await Expect(Page.GetByText("Bike Rental")).ToBeVisibleAsync();
        await Expect(Page.GetByText(identifier)).ToBeVisibleAsync();
    }
}
