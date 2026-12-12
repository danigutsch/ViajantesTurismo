using System.Net;
using ViajantesTurismo.Catalog.Application.IntegrationEvents;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Verifies the Operations inbox routes: what they pass to the inbox query and which filters they refuse.</summary>
public sealed class CatalogInboxOperationsEndpointTests
{
    private const string InboxPath = "/api/v1/catalog/operations/messaging/inbox";

    [Fact]
    public async Task Inbox_health_returns_the_reading_of_the_inbox_query()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var observedAt = new DateTimeOffset(2026, 5, 4, 10, 0, 0, TimeSpan.Zero);
        var query = new StubCatalogInboxOperationsQuery(new GetCatalogInboxHealthDto(2, 7, observedAt), new([], null, null));
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        scenario.Replace<ICatalogInboxOperationsQuery>(query);
        using var client = scenario.CreateClient();

        // Act
        var health = await client.GetFromJsonAsync<GetCatalogInboxHealthDto>(new Uri(InboxPath, UriKind.Relative), ct);

        // Assert
        health.ShouldBe(new GetCatalogInboxHealthDto(2, 7, observedAt));
    }

    [Fact]
    public async Task Inbox_duplicates_pass_the_requested_filters_to_the_inbox_query()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var eventId = Guid.CreateVersion7();
        var afterEventId = Guid.CreateVersion7();
        var row = new CatalogInboxDuplicateRowDto(eventId, 3, new DateTimeOffset(2026, 5, 4, 10, 0, 0, TimeSpan.Zero));
        var query = new StubCatalogInboxOperationsQuery(new GetCatalogInboxHealthDto(0, 0, null), new([row], null, null));
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        scenario.Replace<ICatalogInboxOperationsQuery>(query);
        using var client = scenario.CreateClient();
        var path = $"{InboxPath}/duplicates?eventId={eventId}&afterObservedAt=2026-05-03T00:00:00Z&afterEventId={afterEventId}&limit=5";

        // Act
        var page = await client.GetFromJsonAsync<GetCatalogInboxDuplicatePageDto>(new Uri(path, UriKind.Relative), ct);

        // Assert
        page.ShouldNotBeNull().Rows.ShouldHaveSingleItem().ShouldBe(row);
        query.Filters.ShouldBe(new CatalogInboxDuplicateFilters(
            eventId, new DateTimeOffset(2026, 5, 3, 0, 0, 0, TimeSpan.Zero), afterEventId, 5));
    }

    [Fact]
    public async Task Inbox_duplicates_default_to_the_largest_page()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var query = new StubCatalogInboxOperationsQuery(new GetCatalogInboxHealthDto(0, 0, null), new([], null, null));
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        scenario.Replace<ICatalogInboxOperationsQuery>(query);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri($"{InboxPath}/duplicates", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        query.Filters.ShouldBe(new CatalogInboxDuplicateFilters(Limit: CatalogInboxDuplicateFilters.MaxPageSize));
    }

    [Theory]
    [InlineData("limit=0")]
    [InlineData("limit=26")]
    [InlineData("eventId=00000000-0000-0000-0000-000000000000")]
    [InlineData("afterObservedAt=2026-05-03T00:00:00Z&afterEventId=00000000-0000-0000-0000-000000000000")]
    [InlineData("afterObservedAt=2026-05-03T00:00:00Z")]
    [InlineData("afterEventId=018f3f4e-7b1a-7c3d-9e2f-4a5b6c7d8e9f")]
    public async Task Inbox_duplicates_refuse_filters_outside_the_contract_without_reading_the_inbox(string filters)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var query = new StubCatalogInboxOperationsQuery(new GetCatalogInboxHealthDto(0, 0, null), new([], null, null));
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        scenario.Replace<ICatalogInboxOperationsQuery>(query);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri($"{InboxPath}/duplicates?{filters}", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        query.Filters.ShouldBeNull();
    }
}
