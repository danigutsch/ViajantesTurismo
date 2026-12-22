namespace ViajantesTurismo.Admin.Application.Tests.Steps.Tours;

[Binding]
public sealed class TourUpdateBasePriceSteps(TourContext tourContext)
{
    [Given("a tour exists with base price (.*)")]
    public void GivenATourExistsWithBasePrice(decimal basePrice) => tourContext.Tour = EntityBuilders.BuildTour(new TourOptions(Pricing: new TourPricingOptions(BasePrice: basePrice)));

    [When("I update the base price to (.*)")]
    public void WhenIUpdateTheBasePriceTo(decimal newPrice)
    {
        tourContext.UpdateResult = tourContext.Tour.UpdateBasePrice(newPrice);
    }

    [Then("the tour base price update should succeed")]
    public void ThenTheTourBasePriceUpdateShouldSucceed() => tourContext.UpdateResult.ShouldNotBeNull().ShouldBeSuccess();

    [Then("the tour base price update should fail")]
    public void ThenTheTourBasePriceUpdateShouldFail() => tourContext.UpdateResult.ShouldHaveFailed();

    [Then("the tour should have base price (.*)")]
    public void ThenTheTourShouldHaveBasePrice(decimal expectedPrice)
    {
        tourContext.Tour.Pricing.BasePrice.ShouldBe(expectedPrice);
    }
}
