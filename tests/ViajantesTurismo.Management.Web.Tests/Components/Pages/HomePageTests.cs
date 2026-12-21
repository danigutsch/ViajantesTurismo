using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages;

[TestScope(TestScope.Component)]
public class HomePageTests : BunitContext
{
    [Fact]
    public void Renders_page_title()
    {
        // Act
        var cut = Render<Home>();

        // Assert
        var pageTitle = cut.Find("h1");
        pageTitle.TextContent.ShouldContain("ViajantesTurismo Admin Dashboard", StringComparison.Ordinal);
        pageTitle.InnerHtml.ShouldContain("bi-bicycle", StringComparison.Ordinal);
    }

    [Fact]
    public void Renders_welcome_message()
    {
        // Act
        var cut = Render<Home>();

        // Assert
        var lead = cut.Find("p.lead");
        lead.TextContent.ShouldContain("Welcome to the ViajantesTurismo administration system", StringComparison.Ordinal);
    }

    [Fact]
    public void Renders_tours_management_card()
    {
        // Act
        var cut = Render<Home>();

        // Assert
        cut.ShouldShowCard("Tours Management", "Create and manage bike tour packages", "bi-bicycle");
    }

    [Fact]
    public void Renders_customer_management_card()
    {
        // Act
        var cut = Render<Home>();

        // Assert
        cut.ShouldShowCard("Customer Management", "Manage customer profiles", "bi-people");
    }

    [Fact]
    public void Renders_bookings_management_card()
    {
        // Act
        var cut = Render<Home>();

        // Assert
        cut.ShouldShowCard("Bookings Management", "Track and manage customer bookings", "bi-calendar-check");
    }

    [Fact]
    public void Renders_add_tour_link()
    {
        // Act
        var cut = Render<Home>();

        // Assert
        cut.ShouldOfferButton("addtour", "Add Tour", "btn-primary");
    }

    [Fact]
    public void Renders_view_all_tours_link()
    {
        // Act
        var cut = Render<Home>();

        // Assert
        cut.ShouldOfferButton("tours", "View All", "btn-outline-primary");
    }

    [Fact]
    public void Renders_add_customer_link()
    {
        // Act
        var cut = Render<Home>();

        // Assert
        cut.ShouldOfferButton("customers/create", "Add Customer", "btn-success");
    }

    [Fact]
    public void Renders_view_all_customers_link()
    {
        // Act
        var cut = Render<Home>();

        // Assert
        cut.ShouldOfferButton("customers", "View All", "btn-outline-success");
    }

    [Fact]
    public void Renders_view_all_bookings_link()
    {
        // Act
        var cut = Render<Home>();

        // Assert
        cut.ShouldOfferButton("bookings", "View All", "btn-outline-info");
    }

    [Fact]
    public void Renders_about_section()
    {
        // Act
        var cut = Render<Home>();

        // Assert
        var cards = cut.FindAll(".card");
        var aboutCard = cards.First(c => c.TextContent.Contains("About ViajantesTurismo", StringComparison.Ordinal));

        aboutCard.TextContent.ShouldContain("This administrative platform helps you efficiently manage", StringComparison.Ordinal);
    }

    [Fact]
    public void All_cards_have_bootstrap_border_classes()
    {
        // Act
        var cut = Render<Home>();

        // Assert
        var cards = cut.FindAll(".card.border-primary, .card.border-success, .card.border-info");
        cards.Count.ShouldBe(3);
    }

    [Fact]
    public void Uses_bootstrap_grid_layout()
    {
        // Act
        var cut = Render<Home>();

        // Assert
        var containerFluid = cut.Find(".container-fluid");
        _ = containerFluid.ShouldNotBeNull();

        var rows = cut.FindAll(".row");
        var hasExpectedRows = rows.Count >= 3;
        hasExpectedRows.ShouldBeTrue();
    }
}
