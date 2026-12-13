using SharedKernel.Testing;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Tours;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
public sealed class TourSettingsEndpointTests
{
    private static readonly Uri Endpoint = new("/api/v1/tours/settings", UriKind.Relative);

    [Fact]
    public async Task An_admin_chooses_the_currency_every_operator_then_starts_with()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var factory = TourSettingsTestHost.Create(new InMemoryTourSettingsStore());
        using var admin = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(admin, "Admin");
        using var staff = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(staff, "Operator");

        // Act
        var before = await staff.GetFromJsonAsync<GetTourSettingsDto>(Endpoint, ct);
        using var changed = await admin.PutAsJsonAsync(Endpoint, new UpdateTourSettingsDto { DefaultCurrency = "BRL" }, ct);
        var after = await staff.GetFromJsonAsync<GetTourSettingsDto>(Endpoint, ct);

        // Assert
        before.ShouldNotBeNull().DefaultCurrency.ShouldBe("EUR");
        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        after.ShouldNotBeNull().DefaultCurrency.ShouldBe("BRL");
    }

    [Fact]
    public async Task An_operator_cannot_change_the_settings()
    {
        // Arrange
        var store = new InMemoryTourSettingsStore();
        await using var factory = TourSettingsTestHost.Create(store);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Operator");

        // Act
        using var response = await client.PutAsJsonAsync(Endpoint, new UpdateTourSettingsDto { DefaultCurrency = "BRL" }, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        store.Stored.ShouldBeNull();
    }

    [Fact]
    public async Task A_currency_no_tour_can_be_priced_in_is_a_validation_problem()
    {
        // Arrange
        await using var factory = TourSettingsTestHost.Create(new InMemoryTourSettingsStore());
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        using var response = await client.PutAsJsonAsync(Endpoint, new UpdateTourSettingsDto { DefaultCurrency = "JPY" }, TestContext.Current.CancellationToken);
        var problem = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem.ShouldContain("defaultCurrency", StringComparison.Ordinal);
    }
}
