using SharedKernel.BuildingBlocks;


namespace ViajantesTurismo.Admin.Application.Tests.Steps.Tours;

[Binding]
[Scope(Feature = "Tour Included Services Validation")]
public sealed class TourIncludedServicesValidationSteps(TourContext tourContext)
{
    private static readonly string[] DefaultService = ["Default Service"];
    private List<string> _servicesToUpdate = new();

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
        var currency = ParseCurrency(data["Currency"]);

        tourContext.Tour = Tour.Create(Guid.CreateVersion7(), new TourDefinition(
            data["Identifier"],
            data["Name"],
            DateOnly.FromDateTime(startDate),
            DateOnly.FromDateTime(endDate),
            price,
            singleRoomSupplementPrice,
            regularBikePrice,
            eBikePrice,
            currency,
            4,
            12,
            DefaultService)).Value;
    }

    [When("I update the tour's included services with:")]
    public void WhenIUpdateTheToursIncludedServicesWith(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        _servicesToUpdate = [.. table.Rows.Select(row => row["Service"])];
        tourContext.Tour.UpdateIncludedServices(_servicesToUpdate);
        tourContext.UpdateResult = Result.Ok();
    }

    [When("I update the tour's included services with an empty list")]
    public void WhenIUpdateTheToursIncludedServicesWithAnEmptyList()
    {
        _servicesToUpdate = [];
        tourContext.Tour.UpdateIncludedServices(_servicesToUpdate);
        tourContext.UpdateResult = Result.Ok();
    }

    [When("I update the tour's included services with services containing extra whitespace")]
    public void WhenIUpdateTheToursIncludedServicesWithServicesContainingExtraWhitespace()
    {
        _servicesToUpdate =
        [
            "  Hotel  ",
            "Breakfast   with    extra   spaces",
            "   City  Tour   "
        ];
        tourContext.Tour.UpdateIncludedServices(_servicesToUpdate);
        tourContext.UpdateResult = Result.Ok();
    }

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

    private static Currency ParseCurrency(string currencyCode) => currencyCode.ToUpperInvariant() switch
    {
        "USD" => Currency.Usd,
        "EUR" => Currency.Eur,
        "BRL" => Currency.Brl,
        _ => throw new ArgumentException($"Unknown currency code: {currencyCode}")
    };
}
