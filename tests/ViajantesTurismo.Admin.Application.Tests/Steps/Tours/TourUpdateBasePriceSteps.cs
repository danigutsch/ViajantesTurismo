using SharedKernel.BuildingBlocks;


namespace ViajantesTurismo.Admin.Application.Tests.Steps.Tours;

[Binding]
public sealed class TourUpdateBasePriceSteps(TourContext tourContext)
{
    [Given("a tour exists with base price (.*)")]
    public void GivenATourExistsWithBasePrice(decimal basePrice)
    {
        tourContext.Tour = Tour.Create(Guid.CreateVersion7(), new TourDefinition(
            "TEST2024",
            "Test Tour",
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime.AddMonths(1)),
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime.AddMonths(1).AddDays(7)),
            basePrice,
            500.00m,
            100.00m,
            200.00m,
            Currency.Usd,
            4,
            12,
            ["Hotel", "Breakfast"])).Value;
    }

    [When("I update the base price to (.*)")]
    public void WhenIUpdateTheBasePriceTo(decimal newPrice)
    {
        tourContext.UpdateResult = tourContext.Tour.UpdateBasePrice(newPrice);
    }

    [Then("the tour base price update should succeed")]
    public void ThenTheTourBasePriceUpdateShouldSucceed()
    {
        tourContext.UpdateResult.ShouldNotBeNull();
        tourContext.UpdateResult.Value.IsSuccess.ShouldBeTrue($"Expected success but got error: {tourContext.UpdateResult.Value.ErrorDetails?.Detail}");
    }

    [Then("the tour base price update should fail")]
    public void ThenTheTourBasePriceUpdateShouldFail()
    {
        tourContext.UpdateResult.ShouldNotBeNull();
        tourContext.UpdateResult.Value.IsSuccess.ShouldBeFalse();
    }

    [Then("the tour should have base price (.*)")]
    public void ThenTheTourShouldHaveBasePrice(decimal expectedPrice)
    {
        tourContext.Tour.Pricing.BasePrice.ShouldBe(expectedPrice);
    }
}
