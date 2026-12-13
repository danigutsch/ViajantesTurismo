using System.Net;
using HttpOutcomeKind = SharedKernel.HttpClients.HttpOutcomeKind;
using ContractHttp = SharedKernel.Testing.Contracts.ContractHttpClientTestHelper;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.ContractCategory)]
public sealed class TourSettingsApiClientTests
{
    [Fact]
    public async Task The_settings_are_read_from_their_route()
    {
        // Arrange
        var request = string.Empty;
        using var httpClient = ContractHttp.CreateClient(message =>
        {
            request = $"{message.Method} {message.RequestUri?.PathAndQuery}";
            return ContractHttp.JsonResponse("""{"defaultCurrency":"USD"}""");
        });
        var sut = new ToursApiClient(httpClient);

        // Act
        var outcome = await sut.GetTourSettings(TestContext.Current.CancellationToken);

        // Assert
        request.ShouldBe("GET /api/v1/tours/settings");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.Value.ShouldNotBeNull().DefaultCurrency.ShouldBe("USD");
    }

    [Fact]
    public async Task A_change_puts_the_settings_to_their_route()
    {
        // Arrange
        var request = string.Empty;
        using var httpClient = ContractHttp.CreateClient(message =>
        {
            request = $"{message.Method} {message.RequestUri?.PathAndQuery} {message.Content?.ReadAsStringAsync().GetAwaiter().GetResult()}";
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        var sut = new ToursApiClient(httpClient);

        // Act
        var outcome = await sut.UpdateTourSettings(new UpdateTourSettingsDto { DefaultCurrency = "BRL" }, TestContext.Current.CancellationToken);

        // Assert
        request.ShouldBe("""PUT /api/v1/tours/settings {"defaultCurrency":"BRL"}""");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
    }
}
