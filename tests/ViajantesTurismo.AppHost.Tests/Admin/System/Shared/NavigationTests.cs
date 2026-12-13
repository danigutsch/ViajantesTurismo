using SharedKernel.Testing;
using Microsoft.Playwright;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Bases;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Fixtures;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Helpers;
using ViajantesTurismo.Admin.Testing.Integration.Helpers;
using SharedKernel.Testing.Playwright;
using TestTraits = ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.TestTraits;

namespace ViajantesTurismo.AppHost.Tests.Admin.System.Shared;

[Trait(TestTraitNames.CategoryName, TestTraits.MigrationCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.Shared)]
[TestHost(TestHost.Aspire)]
[TestScope(TestScope.System)]
public class NavigationTests(AspireSystemTestFixture fixture) : AspireSystemTestBase<AspireSystemTestFixture>(fixture)
{
    private const string AddTourTitle = "Add Tour";
    private const string ToursTitle = "Tours";

    [Fact]
    public async Task Can_deep_link_all_routes()
    {
        // Arrange
        var tour = await ApiClient.CreateTour();
        var customer = await ApiClient.CreateCustomer();
        var booking = await ApiClient.CreateBooking(tour.Id, customer.Id);

        // Act
        await NavigationTestHelpers.AssertDeepLink(Page, NavigateTo, "/", "Home - ViajantesTurismo");
        await NavigationTestHelpers.AssertDeepLink(Page, NavigateTo, "/addtour", AddTourTitle);
        await NavigationTestHelpers.AssertDeepLink(Page, NavigateTo, "/tours", ToursTitle);
        await NavigationTestHelpers.AssertDeepLink(Page, NavigateTo, "/customers", "Customers");
        await NavigationTestHelpers.AssertDeepLink(Page, NavigateTo, "/bookings", "Bookings");

        await NavigationTestHelpers.AssertDeepLink(Page, NavigateTo, $"/tours/{tour.Id}", "Tour Details");
        await NavigationTestHelpers.AssertDeepLink(Page, NavigateTo, $"/edittour/{tour.Id}", "Edit Tour");
        await NavigationTestHelpers.AssertDeepLink(Page, NavigateTo, $"/customers/{customer.Id}", "Customer Details");
        await NavigationTestHelpers.AssertDeepLink(Page, NavigateTo, $"/customers/{customer.Id}/edit", "Edit Customer");
        await NavigationTestHelpers.AssertDeepLink(Page, NavigateTo, $"/bookings/{booking.Id}", "Booking Details");
        await NavigationTestHelpers.AssertDeepLink(Page, NavigateTo, $"/bookings/{booking.Id}/edit", "Edit Booking");

        await NavigationTestHelpers.AssertCustomerWizardDeepLink(Page, NavigateTo, NavigationTestRegexes.PersonalInfo(), "Create Customer - Personal Information");
        await NavigationTestHelpers.AssertDeepLink(Page, NavigateTo, "/customers/create/identification", "Create Customer - Identification");
        await NavigationTestHelpers.AssertDeepLink(Page, NavigateTo, "/customers/create/contact", "Create Customer - Contact Information");
        await NavigationTestHelpers.AssertDeepLink(Page, NavigateTo, "/customers/create/address", "Create Customer - Address");
        await NavigationTestHelpers.AssertDeepLink(Page, NavigateTo, "/customers/create/physical", "Create Customer - Physical Information");
        await NavigationTestHelpers.AssertDeepLink(Page, NavigateTo, "/customers/create/accommodation", "Create Customer - Accommodation Preferences");
        await NavigationTestHelpers.AssertDeepLink(Page, NavigateTo, "/customers/create/emergency-contact", "Create Customer - Emergency Contact");
        await NavigationTestHelpers.AssertDeepLink(Page, NavigateTo, "/customers/create/medical", "Create Customer - Medical Information");
        await NavigationTestHelpers.AssertDeepLink(Page, NavigateTo, "/customers/create/review", "Create Customer - Review & Submit");

        // Assert
        await Page.ShouldHaveTitle("Create Customer - Review & Submit");
    }

    [Fact]
    public async Task Can_render_home_page_with_dashboard_content_and_primary_links()
    {
        // Arrange
        var sidebar = Page.Locator(".sidebar");

        // Act
        await NavigateTo("/");

        // Assert
        await Expect(Page.GetHeading("ViajantesTurismo Admin Dashboard")).ToBeVisibleAsync();
        await Expect(Page.GetHeading("Tours Management")).ToBeVisibleAsync();
        await Expect(Page.GetHeading("Customer Management")).ToBeVisibleAsync();
        await Expect(Page.GetHeading("Bookings Management")).ToBeVisibleAsync();

        var content = Page.Locator("article.content");
        await Expect(content.GetLink(AddTourTitle)).ToBeVisibleAsync();
        await Expect(content.GetLink("Add Customer")).ToBeVisibleAsync();
        await Expect(NavigationTestHelpers.GetDashboardListLink(content, "tours")).ToBeVisibleAsync();
        await Expect(NavigationTestHelpers.GetDashboardListLink(content, "customers")).ToBeVisibleAsync();
        await Expect(NavigationTestHelpers.GetDashboardListLink(content, "bookings")).ToBeVisibleAsync();
        await Expect(Page.GetLink("About")).ToBeVisibleAsync();
        await Expect(sidebar.GetLink("Home")).ToHaveClassAsync(NavigationTestRegexes.Active());
    }

    [Fact]
    public async Task Interactive_layout_enables_actions_after_the_dashboard_renders()
    {
        // Arrange
        var interactiveLayout = Page.Locator(".page");

        // Act
        await NavigateTo("/");

        // Assert
        await Expect(Page.GetHeading("ViajantesTurismo Admin Dashboard")).ToBeVisibleAsync();
        await Expect(interactiveLayout).ToHaveAttributeAsync("aria-busy", "false");
    }

    [Fact]
    public async Task Prerendered_routes_block_interaction_until_the_circuit_is_ready()
    {
        // Arrange
        var storageState = await Context.StorageStateAsync();
        await using var noJavaScriptContext = await Browser.NewContextAsync(
            new BrowserNewContextOptions
            {
                IgnoreHTTPSErrors = true,
                JavaScriptEnabled = false,
                StorageState = storageState
            });
        var noJavaScriptPage = await noJavaScriptContext.NewPageAsync();

        // Act
        await noJavaScriptPage.GotoAsync(Fixture.WebAppUrl.ToString(), new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });

        // Assert
        await Expect(noJavaScriptPage.GetHeading("ViajantesTurismo Admin Dashboard")).ToBeVisibleAsync();
        await Expect(noJavaScriptPage.Locator(".page[inert]")).ToBeVisibleAsync();
        await Expect(noJavaScriptPage.Locator(".page")).ToHaveAttributeAsync("aria-busy", "true");
        await Expect(noJavaScriptPage.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Sidebar_navigation_should_update_active_state_for_primary_routes()
    {
        // Arrange
        var tour = await ApiClient.CreateTour();
        var sidebar = Page.Locator(".sidebar");

        // Act
        await NavigateTo("/");

        // Assert
        await NavigationTestHelpers.AssertSidebarNavigation(Page, sidebar, "Tours", NavigationTestRegexes.Tours(), exact: true);
        await NavigationTestHelpers.AssertSidebarNavigation(Page, sidebar, "Bookings", NavigationTestRegexes.Bookings());
        await NavigationTestHelpers.AssertSidebarNavigation(Page, sidebar, "Customers", NavigationTestRegexes.Customers(), exact: true);
        await NavigationTestHelpers.AssertSidebarNavigation(Page, sidebar, "Add Customer", NavigationTestRegexes.CreateCustomer());
        await NavigationTestHelpers.AssertSidebarNavigation(Page, sidebar, AddTourTitle, NavigationTestRegexes.AddTour());
        await NavigationTestHelpers.AssertSidebarNavigation(Page, sidebar, "Home", NavigationTestRegexes.Home());

        // Act
        await NavigateTo($"/tours/{tour.Id}");

        // Assert
        await Expect(Page).ToHaveURLAsync(NavigationTestRegexes.Tour());
        await Expect(sidebar.GetLink("Tours", exact: true)).ToHaveClassAsync(NavigationTestRegexes.Active());
    }

    [Fact]
    public async Task Quick_actions_should_navigate_to_target_pages()
    {
        // Arrange
        // No additional setup required beyond navigating to the dashboard before each quick-action check.

        // Act
        await NavigateTo("/");
        var content = Page.Locator("article.content");
        await content.GetLink(AddTourTitle).ClickAsync();

        // Assert
        await Expect(Page).ToHaveURLAsync(NavigationTestRegexes.AddTour());

        // Act
        await NavigateTo("/");
        await content.GetLink("Add Customer").ClickAsync();

        // Assert
        await Expect(Page).ToHaveURLAsync(NavigationTestRegexes.CreateCustomer());

        // Act
        await NavigateTo("/");
        await NavigationTestHelpers.GetDashboardListLink(content, "tours").ClickAsync();

        // Assert
        await Expect(Page).ToHaveURLAsync(NavigationTestRegexes.Tours());

        // Act
        await NavigateTo("/");
        await NavigationTestHelpers.GetDashboardListLink(content, "customers").ClickAsync();

        // Assert
        await Expect(Page).ToHaveURLAsync(NavigationTestRegexes.Customers());

        // Act
        await NavigateTo("/");
        await NavigationTestHelpers.GetDashboardListLink(content, "bookings").ClickAsync();

        // Assert
        await Expect(Page).ToHaveURLAsync(NavigationTestRegexes.Bookings());
    }
}
