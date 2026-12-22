using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Layout;

namespace ViajantesTurismo.Management.Web.Tests.Components.Layout;

[TestScope(TestScope.Component)]
public class NavMenuTests : BunitContext
{
    private readonly BunitAuthorizationContext authorization;

    public NavMenuTests()
    {
        authorization = AddAuthorization();
    }

    [Fact]
    public void Renders_document_holds_NavLink_for_an_admin()
    {
        // Arrange
        authorization.SignIn("admin@example.test", "Admin");

        // Act
        var cut = Render<NavMenu>();

        // Assert
        cut.ShouldOfferLink("a[href='documents/holds']", "Document holds", "bi-lock");
        cut.Find("a[href='operations']").TextContent.ShouldContain("Operations", StringComparison.Ordinal);
        cut.Find("a[href='operations/branding-recovery']").TextContent.ShouldContain("Branding recovery", StringComparison.Ordinal);
        cut.Find("a[href='operations/disposition-history']").TextContent.ShouldContain("Disposition history", StringComparison.Ordinal);
        cut.Find("a[href='privacy/subject-requests']").TextContent.ShouldContain("Subject requests", StringComparison.Ordinal);
    }

    [Fact]
    public void Hides_document_holds_NavLink_from_an_operator()
    {
        // Arrange
        authorization.SignIn("operator@example.test", "Operator");

        // Act
        var cut = Render<NavMenu>();

        // Assert
        cut.ShouldNotOfferLinksTo("documents/holds", "operations", "operations/document-maintenance", "operations/branding-recovery", "operations/disposition-history", "privacy/subject-requests");
    }

    [Fact]
    public void Dedicated_schedule_controller_can_reach_document_maintenance_without_admin_navigation()
    {
        // Arrange
        authorization.SignIn("scheduler@example.test", "OperationsScheduleController");

        // Act
        var cut = Render<NavMenu>();

        // Assert
        cut.Find("a[href='operations/document-maintenance']").TextContent.ShouldContain("Document maintenance", StringComparison.Ordinal);
        cut.ShouldNotOfferLinksTo("operations", "documents/holds", "operations/branding-recovery", "operations/disposition-history");
    }

    [Fact]
    public void Renders_brand_name()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        var brand = cut.Find(".navbar-brand");
        brand.TextContent.ShouldBe("ViajantesTurismo");
    }

    [Fact]
    public void Renders_home_NavLink()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        cut.ShouldOfferLink("a.nav-link[href='']", "Home", "bi-house-door-fill");
    }

    [Fact]
    public void Renders_add_tour_NavLink()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        cut.ShouldOfferLink("a[href='addtour']", "Add Tour", "bi-plus-square-fill");
    }

    [Fact]
    public void Renders_tours_NavLink()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        cut.ShouldOfferLink("a[href='tours']", "Tours", "bi-list-nested");
    }

    [Fact]
    public void Renders_catalog_NavLink()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        cut.ShouldOfferLink("a[href='catalog/tours']", "Catalog", "bi-card-list");
    }

    [Fact]
    public void Renders_public_content_NavLink()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        cut.ShouldOfferLink("a[href='catalog/content']", "Public Content", "bi-translate");
    }

    [Fact]
    public void Renders_branding_NavLink()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        cut.ShouldOfferLink("a[href='branding']", "Branding", "bi-palette");
    }

    [Fact]
    public void Renders_bookings_NavLink()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        cut.ShouldOfferLink("a[href='bookings']", "Bookings", "bi-calendar-check");
    }

    [Fact]
    public void Renders_add_customer_NavLink()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        cut.ShouldOfferLink("a[href='customers/create']", "Add Customer", "bi-person-plus-fill");
    }

    [Fact]
    public void Renders_customers_NavLink()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        cut.ShouldOfferLink("a[href='customers']", "Customers", "bi-people-fill");
    }

    [Fact]
    public void All_NavLinks_have_nav_link_class()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        var navLinks = cut.FindAll(".nav-link");
        navLinks.Count.ShouldBe(10);
    }

    [Fact]
    public void All_NavLinks_have_icons()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        var navLinks = cut.FindAll(".nav-link");
        foreach (var link in navLinks)
        {
            var icons = link.QuerySelectorAll("span[aria-hidden='true']");
            icons.ShouldNotBeEmpty();
        }
    }

    [Fact]
    public void Has_navbar_toggler_checkbox()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        var toggler = cut.Find("input[type='checkbox'].navbar-toggler");
        toggler.ShouldNotBeNull();
        toggler.GetAttribute("title").ShouldBe("Navigation menu");
    }

    [Fact]
    public void Has_scrollable_navigation_container()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        var scrollable = cut.Find(".nav-scrollable");
        scrollable.ShouldNotBeNull();
    }

    [Fact]
    public void Navigation_uses_flex_column_layout()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        var nav = cut.Find("nav.nav.flex-column");
        nav.ShouldNotBeNull();
    }

    [Fact]
    public void All_nav_items_have_padding()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        var navItems = cut.FindAll(".nav-item.px-3");
        navItems.Count.ShouldBe(10);
    }

    [Fact]
    public void Top_row_has_dark_navbar_theme()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        var topRow = cut.Find(".top-row.navbar.navbar-dark");
        topRow.ShouldNotBeNull();
    }

    [Fact]
    public void Brand_link_points_to_root()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        var brand = cut.Find(".navbar-brand");
        brand.GetAttribute("href").ShouldBe(string.Empty);
    }

    [Fact]
    public void Renders_no_inline_event_handler_that_the_strict_script_policy_blocks()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        var inlineHandlers = cut.FindAll("*")
            .SelectMany(static element => element.Attributes)
            .Where(static attribute => attribute.Name.StartsWith("on", StringComparison.OrdinalIgnoreCase))
            .Select(static attribute => attribute.Name)
            .ToArray();
        inlineHandlers.ShouldBeEmpty();
    }

    [Fact]
    public void Choosing_an_entry_collapses_the_expanded_menu()
    {
        // Arrange
        var cut = Render<NavMenu>();
        cut.Find(".navbar-toggler").Change(true);
        cut.Find(".navbar-toggler").HasAttribute("checked").ShouldBeTrue();

        // Act
        cut.Find(".nav-scrollable").Click();

        // Assert
        cut.Find(".navbar-toggler").HasAttribute("checked").ShouldBeFalse();
    }
}
