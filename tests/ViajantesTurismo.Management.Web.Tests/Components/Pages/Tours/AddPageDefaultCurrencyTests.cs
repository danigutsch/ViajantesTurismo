using System.Net;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using Add = ViajantesTurismo.Management.Web.Components.Pages.Tours.Add;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Tours;

/// <summary>Protects the currency a new tour starts with.</summary>
[TestScope(TestScope.Component)]
public sealed class AddPageDefaultCurrencyTests : BunitContext
{
    private readonly FakeToursApiClient _toursApi = new();

    public AddPageDefaultCurrencyTests()
    {
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(new RecordingUiFailureReporter());
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<IToursApiClient>(_toursApi);
    }

    [Theory]
    [InlineData("BRL")]
    [InlineData("USD")]
    public void A_new_tour_starts_with_the_currency_of_the_settings(string currency)
    {
        // Arrange
        _toursApi.DefaultCurrency = currency;

        // Act
        var cut = Render<Add>();

        // Assert
        cut.Find("#currency").GetAttribute("value").ShouldBe(currency);
    }

    [Fact]
    public void An_unreadable_setting_leaves_the_currency_to_be_chosen()
    {
        // Arrange
        _toursApi.GetTourSettingsOutcome = HttpOutcomeMapper.Status<GetTourSettingsDto>(HttpOutcomeKind.UnexpectedStatus, HttpStatusCode.ServiceUnavailable);
        var cut = Render<Add>();

        // Act
        cut.Find("form").Submit();

        // Assert
        cut.Find("#currency option").TextContent.ShouldBe("Select a currency");
        cut.Find("#currency").GetAttribute("aria-invalid").ShouldBe("true");
        _toursApi.CreateTourRequests.ShouldBeEmpty();
    }
}
