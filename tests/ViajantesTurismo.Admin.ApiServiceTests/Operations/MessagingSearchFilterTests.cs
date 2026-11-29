using System.Text.Json;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Operations;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.ApiServiceTests.Operations;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[Trait(TestTraitNames.HostName, TestTraitValues.TestServerHost)]
public sealed class MessagingSearchFilterTests
{
    private const string CatalogRoute = "/api/v1/operations/messaging/catalog-delivery";
    private const string OutboxRoute = "/api/v1/operations/messaging/outbox";
    private static readonly Guid WorkflowId = Guid.Parse("0190f7a4-5c2e-7d11-8a3b-4c5d6e7f8091");

    [Fact]
    public async Task Catalog_delivery_search_passes_the_exact_workflow_and_consumer_to_the_query()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var query = new StubCatalogDeliveryQuery(MessagingOperationsFixtures.EmptyCatalogPage());
        await using var factory = AdminApiTestHost.Create(services => services.AddSingleton<ICatalogDeliveryQuery>(query));
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        using var response = await client.GetAsync(
            new Uri($"{CatalogRoute}?correlationId={WorkflowId:D}&consumer=catalog&eventType=Tours.Changed%2BV1", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var request = query.Request.ShouldNotBeNull();
        request.WorkflowCorrelationId.ShouldBe(WorkflowId);
        request.EventType.ShouldBe("Tours.Changed+V1");
    }

    [Theory]
    [InlineData("consumer=admin")]
    [InlineData("consumer=Catalog")]
    [InlineData("consumer=%20")]
    [InlineData("correlationId=00000000-0000-0000-0000-000000000000")]
    [InlineData("correlationId=not-a-workflow")]
    public async Task Catalog_delivery_search_rejects_an_unknown_consumer_or_an_empty_workflow(string queryString)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var query = new StubCatalogDeliveryQuery(MessagingOperationsFixtures.EmptyCatalogPage());
        await using var factory = AdminApiTestHost.Create(services => services.AddSingleton<ICatalogDeliveryQuery>(query));
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        using var response = await client.GetAsync(new Uri($"{CatalogRoute}?{queryString}", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        query.Request.ShouldBeNull();
    }

    [Fact]
    public async Task Outbox_search_passes_the_exact_workflow_to_the_query()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var query = new StubOutboxDeliveryQuery(MessagingOperationsFixtures.EmptyOutboxPage());
        await using var factory = AdminApiTestHost.Create(services => services.AddSingleton<IOutboxDeliveryQuery>(query));
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        using var response = await client.GetAsync(new Uri($"{OutboxRoute}?correlationId={WorkflowId:D}", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var request = query.Request.ShouldNotBeNull();
        request.WorkflowCorrelationId.ShouldBe(WorkflowId);
    }

    [Fact]
    public async Task Retained_outbox_lookup_passes_the_exact_workflow_to_the_query()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var query = new StubOutboxDeliveryQuery(MessagingOperationsFixtures.EmptyOutboxPage());
        await using var factory = AdminApiTestHost.Create(services => services.AddSingleton<IOutboxDeliveryQuery>(query));
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        using var response = await client.GetAsync(
            new Uri($"{OutboxRoute}?includePublished=true&eventId=event-1&correlationId={WorkflowId:D}", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var request = query.Request.ShouldNotBeNull();
        request.IncludePublished.ShouldBeTrue();
        request.EventId.ShouldBe("event-1");
        request.WorkflowCorrelationId.ShouldBe(WorkflowId);
    }

    [Fact]
    public async Task Outbox_search_rejects_an_empty_workflow()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var query = new StubOutboxDeliveryQuery(MessagingOperationsFixtures.EmptyOutboxPage());
        await using var factory = AdminApiTestHost.Create(services => services.AddSingleton<IOutboxDeliveryQuery>(query));
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        using var response = await client.GetAsync(
            new Uri($"{OutboxRoute}?correlationId=00000000-0000-0000-0000-000000000000", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        query.Request.ShouldBeNull();
    }

    [Fact]
    public async Task Delivery_rows_expose_the_recorded_workflow_identifier_without_bodies()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var query = new StubCatalogDeliveryQuery(new GetCatalogDeliveryPageDto
        {
            Rows =
            [
                new CatalogDeliveryRowDto
                {
                    StorageId = Guid.CreateVersion7(),
                    EventId = "event-1",
                    EventType = "Tours.Changed+V1",
                    WorkflowCorrelationId = WorkflowId,
                    RecordedAt = DateTimeOffset.UnixEpoch,
                    Attempts = 3,
                    LastAttemptAt = DateTimeOffset.UnixEpoch.AddMinutes(1),
                    NextAttemptAt = null,
                    TerminalAt = DateTimeOffset.UnixEpoch.AddMinutes(1),
                },
            ],
            NextRecordedAt = null,
            NextStorageId = null,
        });
        await using var factory = AdminApiTestHost.Create(services => services.AddSingleton<ICatalogDeliveryQuery>(query));
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        using var response = await client.GetAsync(new Uri(CatalogRoute, UriKind.Relative), ct);
        var document = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var row = document.GetProperty("rows").EnumerateArray().ShouldHaveSingleItem();
        var fields = row.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal).ToArray();
        fields.ShouldBe([
            "attempts", "eventId", "eventType", "lastAttemptAt", "nextAttemptAt", "recordedAt", "storageId",
            "terminalAt", "workflowCorrelationId",
        ]);
        var workflow = row.GetProperty("workflowCorrelationId").GetGuid();
        workflow.ShouldBe(WorkflowId);
    }
}
