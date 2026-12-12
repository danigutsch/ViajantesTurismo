using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.WebUtilities;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

[TestScope(TestScope.Component)]
public sealed class MessagingTriageFilterTests : BunitContext
{
    private const string Workflow = "0190f7a4-5c2e-7d11-8a3b-4c5d6e7f8091";

    private const string DeliveryPage = $$"""
        {
          "rows":[
            {
              "storageId":"22222222-2222-2222-2222-222222222222","eventId":"event-terminal","eventType":"Tours.Changed+V1",
              "workflowCorrelationId":"{{Workflow}}","recordedAt":"2026-11-20T12:00:00Z","attempts":10,
              "lastAttemptAt":"2026-11-20T13:00:00Z","nextAttemptAt":null,"terminalAt":"2026-11-20T13:00:00Z"
            },
            {
              "storageId":"11111111-1111-1111-1111-111111111111","eventId":"event-retry","eventType":"Tours.Changed+V1",
              "workflowCorrelationId":"{{Workflow}}","recordedAt":"2026-11-20T11:00:00Z","attempts":2,
              "lastAttemptAt":"2026-11-20T11:30:00Z","nextAttemptAt":"2026-11-20T14:00:00Z","terminalAt":null
            }
          ],
          "nextRecordedAt":null,"nextStorageId":null
        }
        """;

    private const string OutboxPage = $$"""
        {
          "rows":[
            {
              "storageId":"33333333-3333-3333-3333-333333333333","eventId":"event-pending","eventType":"Tours.Created+V1",
              "workflowCorrelationId":"{{Workflow}}","recordedAt":"2026-11-20T12:00:00Z","attempts":0,
              "lastAttemptAt":null,"nextAttemptAt":null
            }
          ],
          "nextRecordedAt":null,"nextStorageId":null
        }
        """;

    public MessagingTriageFilterTests()
    {
        Services.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 11, 20, 13, 30, 0, TimeSpan.Zero)));
        JSInterop.SetupVoid("Blazor._internal.domWrapper.focus", _ => true).SetVoidResult();
        var authorization = AddAuthorization();
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");
    }

    [Fact]
    public async Task Catalog_delivery_search_sends_the_exact_workflow_and_consumer()
    {
        // Arrange
        using var scenario = new MessagingTriagePageScenario(this, DeliveryPage);

        // Act
        var page = Render<CatalogDelivery>();
        await page.Find("#delivery-correlation-id").ChangeAsync(new ChangeEventArgs { Value = $" {Workflow} " });
        await page.Find("#delivery-consumer").ChangeAsync(new ChangeEventArgs { Value = "catalog" });
        await page.Find("form").SubmitAsync();

        // Assert
        var query = QueryHelpers.ParseQuery(scenario.Queries[^1]);
        query["correlationId"].ToString().ShouldBe(Workflow);
        query["consumer"].ToString().ShouldBe("catalog");
        var workflowCells = page.FindAll("tbody tr").Select(row => row.TextContent).ToArray();
        workflowCells.ShouldAllSatisfy(text => text.ShouldContain(Workflow, StringComparison.Ordinal));
    }

    [Fact]
    public async Task An_invalid_workflow_identifier_is_explained_without_a_request()
    {
        // Arrange
        using var scenario = new MessagingTriagePageScenario(this, DeliveryPage);
        var page = Render<CatalogDelivery>();
        var initialRequests = scenario.Queries.Count;

        // Act
        await page.Find("#delivery-correlation-id").ChangeAsync(new ChangeEventArgs { Value = "not-a-workflow" });
        await page.Find("form").SubmitAsync();

        // Assert
        scenario.Queries.Count.ShouldBe(initialRequests);
        page.Find("[role='alert']").TextContent.ShouldContain("workflow ID", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Only_terminal_deliveries_offer_requeue_and_each_row_offers_body_and_export()
    {
        // Arrange
        using var scenario = new MessagingTriagePageScenario(this, DeliveryPage);
        var page = Render<CatalogDelivery>();

        // Act
        var rows = page.FindAll("tbody tr");
        var terminalButtons = rows[0].QuerySelectorAll("button").Select(button => button.TextContent.Trim()).ToArray();
        var retryButtons = rows[1].QuerySelectorAll("button").Select(button => button.TextContent.Trim()).ToArray();
        await page.FindAll("tbody tr")[0].QuerySelectorAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Requeue")
            .ClickAsync();

        // Assert
        terminalButtons.ShouldBe(["Load body", "Export metadata", "Requeue"]);
        retryButtons.ShouldBe(["Load body", "Export metadata"]);
        var heading = page.Find("#messaging-control-heading").TextContent;
        heading.ShouldContain("Requeue terminal delivery", StringComparison.Ordinal);
        page.Find("#messaging-control-panel").TextContent.ShouldContain("event-terminal", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Outbox_search_sends_the_exact_workflow_and_rows_offer_the_body_on_demand()
    {
        // Arrange
        using var scenario = new MessagingTriagePageScenario(this, OutboxPage);

        // Act
        var page = Render<OutboxDelivery>();
        await page.Find("#outbox-correlation-id").ChangeAsync(new ChangeEventArgs { Value = Workflow });
        await page.Find("form").SubmitAsync();
        await page.FindAll("tbody tr button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Load body").ClickAsync();

        // Assert
        var query = QueryHelpers.ParseQuery(scenario.Queries[^1]);
        query["correlationId"].ToString().ShouldBe(Workflow);
        page.FindAll("pre").ShouldBeEmpty();
        page.Find("#messaging-control-heading").TextContent.ShouldContain("Load outbox body", StringComparison.Ordinal);
    }

}
