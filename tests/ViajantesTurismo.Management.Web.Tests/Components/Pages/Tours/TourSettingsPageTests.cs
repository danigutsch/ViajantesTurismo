using System.Net;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using TourSettings = ViajantesTurismo.Management.Web.Components.Pages.Tours.Settings;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Tours;

/// <summary>Protects the page with the company-wide choices for new tours.</summary>
[TestScope(TestScope.Component)]
public sealed class TourSettingsPageTests : BunitContext
{
    private readonly FakeToursApiClient _toursApi = new();

    public TourSettingsPageTests() => Services.AddSingleton<IToursApiClient>(_toursApi);

    [Fact]
    public void An_admin_changes_the_default_currency()
    {
        // Arrange
        var cut = Render<TourSettings>();
        var shown = cut.Find("#default-currency").GetAttribute("value");

        // Act
        cut.Find("#default-currency").Change("USD");
        cut.Find("form").Submit();

        // Assert
        shown.ShouldBe("EUR");
        _toursApi.DefaultCurrency.ShouldBe("USD");
        cut.Find("[role=status]").TextContent.ShouldBe("The tour settings were saved.");
    }

    [Fact]
    public void A_refused_change_is_reported_and_keeps_the_choice()
    {
        // Arrange
        _toursApi.UpdateTourSettingsOutcome = HttpOutcomeMapper.Status(HttpOutcomeKind.Conflict, HttpStatusCode.Conflict);
        var cut = Render<TourSettings>();

        // Act
        cut.Find("#default-currency").Change("USD");
        cut.Find("form").Submit();

        // Assert
        cut.Find("[role=alert]").TextContent.ShouldBe("The tour settings could not be saved. Try again.");
        cut.Find("#default-currency").GetAttribute("value").ShouldBe("USD");
    }

    [Fact]
    public void Unreadable_settings_can_be_read_again()
    {
        // Arrange
        _toursApi.GetTourSettingsOutcome = HttpOutcomeMapper.Status<GetTourSettingsDto>(HttpOutcomeKind.UnexpectedStatus, HttpStatusCode.ServiceUnavailable);
        var cut = Render<TourSettings>();
        var alert = cut.Find("[role=alert]").TextContent;
        var forms = cut.FindAll("form").Count;
        _toursApi.GetTourSettingsOutcome = null;

        // Act
        cut.Find("button").Click();

        // Assert
        alert.ShouldBe("The tour settings are unavailable.");
        forms.ShouldBe(0);
        cut.Find("#default-currency").GetAttribute("value").ShouldBe("EUR");
    }
}
