namespace ViajantesTurismo.Admin.Application.Tests.Steps.Tours;

[Binding]
[Scope(Feature = "Tour Included Services Validation")]
public sealed class TourIncludedServicesValidationSteps(TourContext tourContext)
{
    private static readonly string[] DefaultService = ["Default Service"];

    [Given("a valid tour exists with the following details:")]
    public void GivenAValidTourExistsWithTheFollowingDetails(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var data = table.Rows.ToDictionary(row => row["Field"], row => row["Value"]);

        var startDate = DateTime.Parse(data["StartDate"], CultureInfo.InvariantCulture).ToUniversalTime();
        var endDate = DateTime.Parse(data["EndDate"], CultureInfo.InvariantCulture).ToUniversalTime();
        var price = decimal.Parse(data["Price"], CultureInfo.InvariantCulture);
        var singleRoomSupplementPrice = decimal.Parse(data["SingleRoomSupplementPrice"], CultureInfo.InvariantCulture);
        var regularBikePrice = decimal.Parse(data["RegularBikePrice"], CultureInfo.InvariantCulture);
        var eBikePrice = decimal.Parse(data["EBikePrice"], CultureInfo.InvariantCulture);
        var currency = EntityBuilders.ParseCurrency(data["Currency"].ToUpperInvariant());

        tourContext.HaveStoredTour(new TourOptions(
            Identifier: data["Identifier"],
            Name: data["Name"],
            Schedule: new TourScheduleOptions(StartDate: startDate, EndDate: endDate),
            Pricing: new TourPricingOptions(price, singleRoomSupplementPrice, regularBikePrice, eBikePrice, currency),
            IncludedServices: DefaultService));
    }

    [When("I update the tour's included services with:")]
    public async Task WhenIUpdateTheToursIncludedServicesWith(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        tourContext.UpdateResult = await tourContext.UpdateIncludedServices([.. table.Rows.Select(row => row["Service"])]);
    }

    [When("I update the tour's included services with an empty list")]
    public async Task WhenIUpdateTheToursIncludedServicesWithAnEmptyList() =>
        tourContext.UpdateResult = await tourContext.UpdateIncludedServices([]);

    [When("I update the tour's included services with services containing extra whitespace")]
    public async Task WhenIUpdateTheToursIncludedServicesWithServicesContainingExtraWhitespace() =>
        tourContext.UpdateResult = await tourContext.UpdateIncludedServices(
        [
            "  Hotel  ",
            "Breakfast   with    extra   spaces",
            "   City  Tour   "
        ]);

    [Then("the tour update should succeed")]
    public void ThenTheTourUpdateShouldSucceed()
    {
        var result = tourContext.UpdateResult.ShouldNotBeNull();
        result.IsSuccess.ShouldBeTrue($"Expected success but got failure: {result.ErrorDetails?.Detail ?? "Unknown error"}");
    }

    [Then(@"the tour should have (\d+) included services")]
    public void ThenTheTourShouldHaveDIncludedServices(int expectedCount)
    {
        tourContext.Tour.IncludedServices.Count.ShouldBe(expectedCount);
    }

    [Then("the services should be properly sanitized")]
    public void ThenTheServicesShouldBeProperlySanitized()
    {
        var services = tourContext.Tour.IncludedServices;

        foreach (var service in services)
        {
            service.ShouldBe(service.Trim());
        }

        services.ShouldNotContain(s => s.Contains("  ", StringComparison.Ordinal));
    }

    [Then(@"the included services should contain ""(.*)""")]
    public void ThenTheIncludedServicesShouldContain(string expectedService)
    {
        tourContext.Tour.IncludedServices.ShouldContain(expectedService, StringComparer.Ordinal);
    }
}
