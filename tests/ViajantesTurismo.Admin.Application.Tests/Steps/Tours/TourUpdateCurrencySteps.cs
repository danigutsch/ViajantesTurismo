
namespace ViajantesTurismo.Admin.Application.Tests.Steps.Tours;

[Binding]
public sealed class TourUpdateCurrencySteps(TourContext tourContext)
{
    [Given(@"a tour exists with currency ""(.*)"" and has (\d+) booking")]
    public void GivenATourExistsWithCurrencyAndHasBooking(string currencyCode, int bookingCount)
    {
        GivenATourExistsWithCurrency(currencyCode);
        for (var i = 0; i < bookingCount; i++)
        {
            tourContext.AddBooking(BookingRequests.For());
        }
    }

    [Given(@"a tour exists with currency ""(.*)""")]
    public void GivenATourExistsWithCurrency(string currencyCode) => tourContext.Tour = EntityBuilders.BuildTour(new TourOptions(
        Pricing: new TourPricingOptions(Currency: EntityBuilders.ParseCurrency(currencyCode))));

    [When(@"I update the currency to ""(.*)""")]
    [When(@"I try to update the currency to ""(.*)""")]
    public void WhenIUpdateTheCurrencyTo(string currencyCode) => tourContext.UpdateResult = tourContext.Tour.UpdateCurrency(EntityBuilders.ParseCurrency(currencyCode));

    [Then(@"the tour should have currency ""(.*)""")]
    public void ThenTheTourShouldHaveCurrency(string expectedCurrencyCode)
    {
        var expectedCurrency = EntityBuilders.ParseCurrency(expectedCurrencyCode);
        tourContext.Tour.Pricing.Currency.ShouldBe(expectedCurrency);
    }

    [Then("the currency update should fail")]
    public void ThenTheCurrencyUpdateShouldFail() => tourContext.UpdateResult.ShouldHaveFailed();
}
