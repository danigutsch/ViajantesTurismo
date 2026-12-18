using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Tests.Api;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.EndpointCategory)]
[Trait(SharedKernel.Testing.TestTraitNames.HostName, SharedKernel.Testing.TestTraitValues.TestServerHost)]
public sealed class CustomerOptionsEndpointTests
{
    [Fact]
    public async Task Authorized_customer_reader_can_request_bounded_companion_choices()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (testHost, queries) = AdminHypermediaPathBase.CreateHost();
        await using var factory = testHost;
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Reader");

        // Act
        using var query = JsonContent.Create(new CustomerOptionSearchDto("Jose", 10));
        using var response = await client.PostAsync(
            new Uri($"{AdminHypermediaPathBase.Prefix}/api/v1/customers/options/search", UriKind.Relative), query, ct);
        var result = await response.Content.ReadFromJsonAsync<GetCustomerOptionsDto>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var choices = result.ShouldNotBeNull();
        choices.Total.ShouldBe(1);
        choices.Items.ShouldHaveSingleItem().Id.ShouldBe(queries.Customer.Id);
    }

    [Theory]
    [InlineData("Operator", CustomerFieldAccess.Masked, false)]
    [InlineData("Reader", CustomerFieldAccess.Full, true)]
    [InlineData("Admin", CustomerFieldAccess.Full, true)]
    public async Task The_email_address_is_part_of_a_choice_only_for_a_caller_who_may_read_contact_details(
        string role, CustomerFieldAccess expectedAccess, bool expectsEmail)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (testHost, queries) = AdminHypermediaPathBase.CreateHost();
        await using var factory = testHost;
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, role);

        // Act
        using var query = JsonContent.Create(new CustomerOptionSearchDto("Jose", 10));
        using var response = await client.PostAsync(
            new Uri($"{AdminHypermediaPathBase.Prefix}/api/v1/customers/options/search", UriKind.Relative), query, ct);
        var result = await response.Content.ReadFromJsonAsync<GetCustomerOptionsDto>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var choice = result.ShouldNotBeNull().Items.ShouldHaveSingleItem();
        choice.Email.ShouldBe(expectsEmail ? queries.Customer.Email : null);
        queries.Accesses.ShouldHaveSingleItem().ShouldBe(expectedAccess);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Unlisted", HttpStatusCode.Forbidden)]
    public async Task Customers_search_requires_customer_read_access(string? role, HttpStatusCode status)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var factory = AdminApiTestHost.Create();
        using var client = factory.CreateClient();
        if (role is not null)
        {
            AdminApiTestHost.ConfigureAuthenticatedClient(client, role);
        }

        // Act
        using var query = JsonContent.Create(new CustomerOptionSearchDto(null, 10));
        using var response = await client.PostAsync(new Uri("/api/v1/customers/options/search", UriKind.Relative), query, ct);

        // Assert
        response.StatusCode.ShouldBe(status);
    }

    [Theory]
    [InlineData(201, 10)]
    [InlineData(0, 0)]
    public async Task Rejects_invalid_search_bounds(int queryLength, int limit)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var factory = AdminApiTestHost.Create();
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Reader");

        // Act
        using var query = JsonContent.Create(new CustomerOptionSearchDto(new string('x', queryLength), limit));
        using var response = await client.PostAsync(new Uri("/api/v1/customers/options/search", UriKind.Relative), query, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
