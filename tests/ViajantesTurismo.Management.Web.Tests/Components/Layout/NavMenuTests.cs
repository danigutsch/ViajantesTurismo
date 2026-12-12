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
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");

        // Act
        var cut = Render<NavMenu>();

        // Assert
        var holdsLink = cut.Find("a[href='documents/holds']");
        holdsLink.TextContent.ShouldContain("Document holds", StringComparison.Ordinal);
        holdsLink.InnerHtml.ShouldContain("bi-lock", StringComparison.Ordinal);
        cut.Find("a[href='operations']").TextContent.ShouldContain("Operations", StringComparison.Ordinal);
        cut.Find("a[href='operations/branding-recovery']").TextContent.ShouldContain("Branding recovery", StringComparison.Ordinal);
        cut.Find("a[href='operations/disposition-history']").TextContent.ShouldContain("Disposition history", StringComparison.Ordinal);
        cut.Find("a[href='privacy/subject-requests']").TextContent.ShouldContain("Subject requests", StringComparison.Ordinal);
    }

    [Fact]
    public void Hides_document_holds_NavLink_from_an_operator()
    {
        // Arrange
        authorization.SetAuthorized("operator@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Operator");

        // Act
        var cut = Render<NavMenu>();

        // Assert
        cut.FindAll("a[href='documents/holds']").ShouldBeEmpty();
        cut.FindAll("a[href='operations']").ShouldBeEmpty();
        cut.FindAll("a[href='operations/document-maintenance']").ShouldBeEmpty();
        cut.FindAll("a[href='operations/branding-recovery']").ShouldBeEmpty();
        cut.FindAll("a[href='operations/disposition-history']").ShouldBeEmpty();
        cut.FindAll("a[href='privacy/subject-requests']").ShouldBeEmpty();
    }

    [Fact]
    public void Dedicated_schedule_controller_can_reach_document_maintenance_without_admin_navigation()
    {
        // Arrange
        authorization.SetAuthorized("scheduler@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("OperationsScheduleController");

        // Act
        var cut = Render<NavMenu>();

        // Assert
        cut.Find("a[href='operations/document-maintenance']").TextContent.ShouldContain("Document maintenance", StringComparison.Ordinal);
        cut.FindAll("a[href='operations']").ShouldBeEmpty();
        cut.FindAll("a[href='documents/holds']").ShouldBeEmpty();
        cut.FindAll("a[href='operations/branding-recovery']").ShouldBeEmpty();
        cut.FindAll("a[href='operations/disposition-history']").ShouldBeEmpty();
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
        var homeLinks = cut.FindAll("a.nav-link[href='']");
        var homeLink = homeLinks[0];
        homeLink.TextContent.ShouldContain("Home", StringComparison.Ordinal);
        homeLink.InnerHtml.ShouldContain("bi-house-door-fill", StringComparison.Ordinal);
    }

    [Fact]
    public void Renders_add_tour_NavLink()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        var addTourLink = cut.Find("a[href='addtour']");
        addTourLink.TextContent.ShouldContain("Add Tour", StringComparison.Ordinal);
        addTourLink.InnerHtml.ShouldContain("bi-plus-square-fill", StringComparison.Ordinal);
    }

    [Fact]
    public void Renders_tours_NavLink()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        var toursLink = cut.Find("a[href='tours']");
        toursLink.TextContent.ShouldContain("Tours", StringComparison.Ordinal);
        toursLink.InnerHtml.ShouldContain("bi-list-nested", StringComparison.Ordinal);
    }

    [Fact]
    public void Renders_catalog_NavLink()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        var catalogLink = cut.Find("a[href='catalog/tours']");
        catalogLink.TextContent.ShouldContain("Catalog", StringComparison.Ordinal);
        catalogLink.InnerHtml.ShouldContain("bi-card-list", StringComparison.Ordinal);
    }

    [Fact]
    public void Renders_public_content_NavLink()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        var publicContentLink = cut.Find("a[href='catalog/content']");
        publicContentLink.TextContent.ShouldContain("Public Content", StringComparison.Ordinal);
        publicContentLink.InnerHtml.ShouldContain("bi-translate", StringComparison.Ordinal);
    }

    [Fact]
    public void Renders_branding_NavLink()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        var brandingLink = cut.Find("a[href='branding']");
        brandingLink.TextContent.ShouldContain("Branding", StringComparison.Ordinal);
        brandingLink.InnerHtml.ShouldContain("bi-palette", StringComparison.Ordinal);
    }

    [Fact]
    public void Renders_bookings_NavLink()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        var bookingsLink = cut.Find("a[href='bookings']");
        bookingsLink.TextContent.ShouldContain("Bookings", StringComparison.Ordinal);
        bookingsLink.InnerHtml.ShouldContain("bi-calendar-check", StringComparison.Ordinal);
    }

    [Fact]
    public void Renders_add_customer_NavLink()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        var addCustomerLink = cut.Find("a[href='customers/create']");
        addCustomerLink.TextContent.ShouldContain("Add Customer", StringComparison.Ordinal);
        addCustomerLink.InnerHtml.ShouldContain("bi-person-plus-fill", StringComparison.Ordinal);
    }

    [Fact]
    public void Renders_customers_NavLink()
    {
        // Act
        var cut = Render<NavMenu>();

        // Assert
        var customersLink = cut.Find("a[href='customers']");
        customersLink.TextContent.ShouldContain("Customers", StringComparison.Ordinal);
        customersLink.InnerHtml.ShouldContain("bi-people-fill", StringComparison.Ordinal);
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
