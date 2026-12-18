using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Tests.Api;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.EndpointCategory)]
[Trait(SharedKernel.Testing.TestTraitNames.HostName, SharedKernel.Testing.TestTraitValues.TestServerHost)]
public sealed class CustomerPageEndpointTests
{
    [Fact]
    public async Task Admin_can_read_a_bounded_customer_page()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (testHost, queries) = AdminHypermediaPathBase.CreateHost();
        await using var factory = testHost;
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        using var response = await client.GetAsync(
            new Uri($"{AdminHypermediaPathBase.Prefix}/api/v1/customers/page?page=2&sort=nationality&descending=true", UriKind.Relative), ct);
        var page = await response.Content.ReadFromJsonAsync<GetCustomerPageDto>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.ShouldNotBeNull();
        page.Total.ShouldBe(1);
        var expected = queries.Customer;
        var row = page.Items.ShouldHaveSingleItem();
        var fields = row with
        {
            Links = null
        };
        fields.ShouldBe(new GetCustomerListItemDto(expected.Id, expected.FirstName, expected.LastName,
            expected.Email, expected.Mobile, expected.Nationality));
        row.Links.ShouldNotBeNull().ShouldHaveSingleItem(link => link.Rel == "collection")
            .Href.ShouldBe($"{AdminHypermediaPathBase.Prefix}/api/v1/customers/page");
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Unlisted", HttpStatusCode.Forbidden)]
    public async Task Customer_pages_require_the_customer_read_grant(string? role, HttpStatusCode status)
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
        using var response = await client.GetAsync(new Uri("/api/v1/customers/page", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(status);
    }

    [Fact]
    public async Task Operator_reads_names_only_and_the_store_is_told_to_mask()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (testHost, queries) = AdminHypermediaPathBase.CreateHost();
        await using var factory = testHost;
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Operator");

        // Act
        using var response = await client.GetAsync(new Uri($"{AdminHypermediaPathBase.Prefix}/api/v1/customers/page", UriKind.Relative), ct);
        var page = await response.Content.ReadFromJsonAsync<GetCustomerPageDto>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.ShouldNotBeNull().FieldsMasked.ShouldBeTrue();
        var row = page.Items.ShouldHaveSingleItem();
        row.ShouldBe(new GetCustomerListItemDto(queries.Customer.Id, queries.Customer.FirstName, queries.Customer.LastName, null, null, null));
        row.Links.ShouldBeNull();
        queries.Accesses.ShouldHaveSingleItem().ShouldBe(CustomerFieldAccess.Masked);
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Reader")]
    public async Task Admin_and_reader_read_every_field_and_the_store_is_told_so(string role)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (testHost, queries) = AdminHypermediaPathBase.CreateHost();
        await using var factory = testHost;
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, role);

        // Act
        using var response = await client.GetAsync(new Uri($"{AdminHypermediaPathBase.Prefix}/api/v1/customers/page", UriKind.Relative), ct);
        var page = await response.Content.ReadFromJsonAsync<GetCustomerPageDto>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.ShouldNotBeNull().FieldsMasked.ShouldBeFalse();
        page.Items.ShouldHaveSingleItem().Email.ShouldBe(queries.Customer.Email);
        queries.Accesses.ShouldHaveSingleItem().ShouldBe(CustomerFieldAccess.Full);
    }

    [Theory]
    [InlineData("email")]
    [InlineData("nationality")]
    public async Task Operator_cannot_sort_by_a_field_that_is_hidden(string sort)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (testHost, queries) = AdminHypermediaPathBase.CreateHost();
        await using var factory = testHost;
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Operator");

        // Act
        using var response = await client.GetAsync(new Uri($"{AdminHypermediaPathBase.Prefix}/api/v1/customers/page?sort={sort}", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        queries.Accesses.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("name")]
    [InlineData("Name")]
    public async Task Operator_can_sort_by_name(string sort)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (testHost, _) = AdminHypermediaPathBase.CreateHost();
        await using var factory = testHost;
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Operator");

        // Act
        using var response = await client.GetAsync(new Uri($"{AdminHypermediaPathBase.Prefix}/api/v1/customers/page?sort={sort}&descending=true", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Operator_cannot_read_a_customer_record()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (testHost, queries) = AdminHypermediaPathBase.CreateHost();
        await using var factory = testHost;
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Operator");

        // Act
        using var response = await client.GetAsync(
            new Uri($"{AdminHypermediaPathBase.Prefix}/api/v1/customers/{queries.Customer.Id}", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("99")]
    public async Task Customer_pages_reject_unknown_sort_keys(string sort)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var factory = AdminApiTestHost.Create();
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Reader");

        // Act
        using var response = await client.GetAsync(new Uri($"/api/v1/customers/page?sort={sort}", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
