using Microsoft.Extensions.Logging.Abstractions;
using SharedKernel.Testing;
using SharedKernel.Testing.AspNetCore;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.AppHost.Tests.Management;

/// <summary>Verifies against PostgreSQL that a caller without the sensitive customer permission never reads contact details from the store.</summary>
[Trait(TestTraitNames.AreaName, "management-web")]
[TestScope(TestScope.Integration)]
public sealed class MaskedCustomerReadTests(HostedTestFixture fixture)
{
    [Theory]
    [InlineData("Operator", true)]
    [InlineData("Reader", false)]
    public async Task The_customer_list_and_choices_read_contact_details_only_for_a_caller_who_may_see_them(string role, bool masked)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.Databases.Create(ct);
        await CustomerOptionPostgreSqlScenario.Seed(database.ConnectionString, total: 3, matching: 3, ct);
        var probe = new CustomerOptionQueryProbe();
        await using var adminApi = CustomerOptionPostgreSqlScenario.Host(database.ConnectionString, probe);
        using var adminHttp = adminApi.CreateClient();
        ApiTestAuthentication.ConfigureAuthenticatedClient(adminHttp, CustomerOptionPostgreSqlScenario.Audience, role);
        var client = new CustomersApiClient(adminHttp, NullLogger<CustomersApiClient>.Instance);

        // Act
        var page = await client.GetCustomerPage(1, CustomerPageSort.Name, descending: false, ct);
        var sensitiveReadsByPage = probe.SensitiveReads;
        var choices = await client.SearchCustomerOptions(new CustomerOptionSearchDto(null, 10), ct);

        // Assert
        var rows = page.Value.ShouldNotBeNull();
        rows.FieldsMasked.ShouldBe(masked);
        var hiddenRows = rows.Items.Count(item => item.Email is null && item.Mobile is null && item.Nationality is null);
        hiddenRows.ShouldBe(masked ? rows.Items.Count : 0);
        var options = choices.Value.ShouldNotBeNull();
        options.Items.Count(item => item.Email is null).ShouldBe(masked ? options.Items.Count : 0);
        if (masked)
        {
            sensitiveReadsByPage.ShouldBe(0);
            probe.SensitiveReads.ShouldBe(0);
        }
        else
        {
            probe.SensitiveReads.ShouldBeGreaterThan(0);
        }
    }
}
