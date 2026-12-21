
namespace ViajantesTurismo.Admin.Api.Tests.Api.Tours;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.EndpointCategory)]
[Trait(SharedKernel.Testing.TestTraitNames.HostName, SharedKernel.Testing.TestTraitValues.TestServerHost)]
public sealed class TourCurrencyEndpointTests
{
    [Theory]
    [InlineData("\"JPY\"")]
    [InlineData("\"GBP\"")]
    [InlineData("\"Euro\"")]
    [InlineData("\"UsDollar\"")]
    [InlineData("\"EU\"")]
    [InlineData("\"EURO\"")]
    [InlineData("\"E1R\"")]
    [InlineData("\"\"")]
    public async Task Creating_a_tour_with_an_unsupported_or_malformed_currency_code_is_a_currency_validation_error(string currencyJson)
    {
        // Arrange
        await using var api = TourCreationApiScenario.Create();
        using var content = TourRequestJson.WithCurrency(currencyJson);

        // Act
        using var response = await api.Client.PostAsync(new Uri("/api/v1/tours/", UriKind.Relative), content, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.ShouldContain("urrency", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("true")]
    [InlineData("null")]
    public async Task Creating_a_tour_with_a_currency_that_is_not_a_string_is_rejected(string currencyJson)
    {
        // Arrange
        await using var api = TourCreationApiScenario.Create();
        using var content = TourRequestJson.WithCurrency(currencyJson);

        // Act
        using var response = await api.Client.PostAsync(new Uri("/api/v1/tours/", UriKind.Relative), content, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
