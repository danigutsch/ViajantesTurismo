using SharedKernel.Testing;
using System.Net;
using ViajantesTurismo.AppHost.Tests.Admin.Api.Infrastructure;
using ViajantesTurismo.Admin.Contracts.Application;
namespace ViajantesTurismo.AppHost.Tests.Admin.Api.Customers;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.Aspire)]
[TestScope(TestScope.Integration)]
public sealed class CustomerApiAuthorizationTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task Authenticated_operator_can_read_tours_but_cannot_read_customer_pii()
    {
        // Arrange
        using var client = await fixture.CreateOperatorClient(TestContext.Current.CancellationToken);
        var customerId = Guid.Parse("019f95ee-9237-7a27-a456-1b578bd5fb6d");

        // Act
        using var toursResponse = await client.GetAsync(
            new Uri("/api/v1/tours/page", UriKind.Relative),
            TestContext.Current.CancellationToken);
        using var customersResponse = await client.GetAsync(
            new Uri("/api/v1/customers/page", UriKind.Relative),
            TestContext.Current.CancellationToken);
        using var customerResponse = await client.GetAsync(
            new Uri($"/api/v1/customers/{customerId}", UriKind.Relative),
            TestContext.Current.CancellationToken);
        var customersPage = await customersResponse.Content.ReadFromJsonAsync<GetCustomerPageDto>(TestContext.Current.CancellationToken);
        var customerBody = await customerResponse.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        toursResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        customersResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        var page = customersPage.ShouldNotBeNull();
        page.FieldsMasked.ShouldBeTrue();
        page.Items.Count(item => item.Email is not null || item.Mobile is not null || item.Nationality is not null).ShouldBe(0);
        customerResponse.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        customerBody.ShouldBeEmpty();
    }
}
