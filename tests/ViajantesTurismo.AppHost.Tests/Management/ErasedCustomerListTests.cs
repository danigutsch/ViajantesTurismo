using Microsoft.Extensions.Logging.Abstractions;
using SharedKernel.Testing;
using SharedKernel.Testing.AspNetCore;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;
using ViajantesTurismo.Admin.Domain.Customers;

namespace ViajantesTurismo.AppHost.Tests.Management;

/// <summary>Verifies against PostgreSQL that an erased customer is no longer listed or offered for a booking.</summary>
[Trait(TestTraitNames.AreaName, "management-web")]
[TestScope(TestScope.Integration)]
public sealed class ErasedCustomerListTests(HostedTestFixture fixture)
{
    [Fact]
    public async Task An_erased_customer_is_left_out_of_the_customer_list_and_the_booking_choices()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.Databases.Create(ct);
        var customers = await CustomerOptionPostgreSqlScenario.Seed(database.ConnectionString, total: 3, matching: 3, ct);
        var erasedId = customers[0];
        await CustomerOptionPostgreSqlScenario.Erase(database.ConnectionString, erasedId, ct);
        await using var adminApi = CustomerOptionPostgreSqlScenario.Host(database.ConnectionString, new CustomerOptionQueryProbe());
        using var adminHttp = adminApi.CreateClient();
        ApiTestAuthentication.ConfigureAuthenticatedClient(adminHttp, CustomerOptionPostgreSqlScenario.Audience, "Reader");
        var client = new CustomersApiClient(adminHttp, NullLogger<CustomersApiClient>.Instance);

        // Act
        var page = await client.GetCustomerPage(1, CustomerPageSort.Name, descending: false, ct);
        var choices = await client.SearchCustomerOptions(new CustomerOptionSearchDto(null, 10), ct);
        var byPlaceholder = await client.SearchCustomerOptions(new CustomerOptionSearchDto(Customer.AnonymizedText, 10), ct);
        var byId = await client.SearchCustomerOptions(new CustomerOptionSearchDto(erasedId.ToString("D"), 1), ct);

        // Assert
        page.Value.ShouldNotBeNull().Total.ShouldBe(2);
        page.Value.Items.ShouldNotContain(item => item.Id == erasedId);
        choices.Value.ShouldNotBeNull().Total.ShouldBe(2);
        choices.Value.Items.ShouldNotContain(item => item.Id == erasedId);
        byPlaceholder.Value.ShouldNotBeNull().Items.ShouldBeEmpty();
        byId.Value.ShouldNotBeNull().Items.ShouldBeEmpty();
    }
}
