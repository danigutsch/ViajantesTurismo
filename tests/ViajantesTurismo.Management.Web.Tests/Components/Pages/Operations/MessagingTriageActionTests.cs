using Microsoft.AspNetCore.Components;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

[TestScope(TestScope.Component)]
public sealed class MessagingTriageActionTests : BunitContext
{
    private const string DeliveryPage = """
        {"rows":[{"storageId":"22222222-2222-2222-2222-222222222222","eventId":"event-terminal","eventType":"Tours.Changed+V1",
          "recordedAt":"2026-11-20T12:00:00Z","attempts":10,"lastAttemptAt":"2026-11-20T13:00:00Z","nextAttemptAt":null,
          "terminalAt":"2026-11-20T13:00:00Z"}],"nextRecordedAt":null,"nextStorageId":null}
        """;

    private const string OutboxPage = """
        {"rows":[{"storageId":"33333333-3333-3333-3333-333333333333","eventId":"event-pending","eventType":"Tours.Created+V1",
          "recordedAt":"2026-11-20T12:00:00Z","attempts":0,"lastAttemptAt":null,"nextAttemptAt":null}],
         "nextRecordedAt":null,"nextStorageId":null}
        """;

    private const string RetainedWorkflow = "0190f7a4-5c2e-7d11-8a3b-4c5d6e7f8091";

    private const string RetainedOutboxPage = """
        {"rows":[{"storageId":"33333333-3333-3333-3333-333333333333","eventId":"event-pending","eventType":"Tours.Created+V1",
          "workflowCorrelationId":"0190f7a4-5c2e-7d11-8a3b-4c5d6e7f8091","recordedAt":"2026-11-20T12:00:00Z","attempts":0,
          "lastAttemptAt":"2026-11-20T12:01:00Z","nextAttemptAt":null,"publishedAt":"2026-11-20T12:01:00Z"}],
         "nextRecordedAt":null,"nextStorageId":null,"includesPublished":true}
        """;

    public MessagingTriageActionTests()
    {
        Services.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 11, 20, 13, 30, 0, TimeSpan.Zero)));
        JSInterop.SetupVoid("Blazor._internal.domWrapper.focus", _ => true).SetVoidResult();
        var authorization = AddAuthorization();
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");
    }

    [Theory]
    [InlineData("Load body", "Load delivery body")]
    [InlineData("Export metadata", "Export delivery metadata")]
    public async Task Each_delivery_action_opens_its_panel_and_cancel_closes_it(string action, string title)
    {
        // Arrange
        using var scenario = new MessagingTriagePageScenario(this, DeliveryPage);
        var page = Render<CatalogDelivery>();

        // Act
        await page.FindAll("tbody tr button").ShouldHaveSingleItem(button => button.TextContent.Trim() == action).ClickAsync();
        var heading = page.Find("#messaging-control-heading").TextContent;
        await MessagingControlScenario.FindButton(page, "Cancel").ClickAsync();

        // Assert
        heading.ShouldBe(title);
        page.FindAll("#messaging-control-panel").ShouldBeEmpty();
    }

    [Fact]
    public async Task An_accepted_requeue_reloads_the_same_delivery_search()
    {
        // Arrange
        using var scenario = new MessagingTriagePageScenario(this, DeliveryPage);
        var page = Render<CatalogDelivery>();
        await page.FindAll("tbody tr button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Requeue").ClickAsync();
        var readsBeforeRequeue = scenario.Queries.Count(query => query.Contains("limit=", StringComparison.Ordinal));

        // Act
        await page.Find("#messaging-control-reason").InputAsync(new ChangeEventArgs { Value = "Cause fixed in Catalog." });
        await MessagingControlScenario.FindButton(page, "Confirm").ClickAsync();

        // Assert
        var readsAfterRequeue = scenario.Queries.Count(query => query.Contains("limit=", StringComparison.Ordinal));
        readsAfterRequeue.ShouldBe(readsBeforeRequeue + 1);
        page.Find("#messaging-control-panel [role='status']").TextContent.ShouldContain("Requeue accepted", StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_outbox_export_action_opens_its_panel_and_cancel_closes_it()
    {
        // Arrange
        using var scenario = new MessagingTriagePageScenario(this, OutboxPage);
        var page = Render<OutboxDelivery>();

        // Act
        await page.FindAll("tbody tr button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Export metadata").ClickAsync();
        var heading = page.Find("#messaging-control-heading").TextContent;
        await MessagingControlScenario.FindButton(page, "Cancel").ClickAsync();

        // Assert
        heading.ShouldBe("Export delivery metadata");
        page.FindAll("#messaging-control-panel").ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_outbox_rejects_an_invalid_workflow(bool retained)
    {
        // Arrange
        using var scenario = new MessagingTriagePageScenario(this, OutboxPage);
        var page = Render<OutboxDelivery>();
        var initialRequests = scenario.Queries.Count;

        // Act
        await page.Find("#outbox-event-id").ChangeAsync(new ChangeEventArgs { Value = "event-pending" });
        await page.Find("#outbox-include-published").ChangeAsync(new ChangeEventArgs { Value = retained });
        await page.Find("#outbox-correlation-id").ChangeAsync(new ChangeEventArgs { Value = "not-a-workflow" });
        await page.Find("form").SubmitAsync();

        // Assert
        scenario.Queries.Count.ShouldBe(initialRequests);
        page.Find("[role='alert']").TextContent.ShouldContain("workflow ID", StringComparison.Ordinal);
        page.FindAll("nav button").ShouldBeEmpty();
    }

    [Fact]
    public async Task The_retained_outbox_lookup_sends_the_workflow_with_the_exact_event()
    {
        // Arrange
        using var scenario = new MessagingTriagePageScenario(this, RetainedOutboxPage);
        var page = Render<OutboxDelivery>();
        var initialRequests = scenario.Queries.Count;

        // Act
        await page.Find("#outbox-event-id").ChangeAsync(new ChangeEventArgs { Value = "event-pending" });
        await page.Find("#outbox-include-published").ChangeAsync(new ChangeEventArgs { Value = true });
        await page.Find("#outbox-correlation-id").ChangeAsync(new ChangeEventArgs { Value = RetainedWorkflow });
        await page.Find("form").SubmitAsync();

        // Assert
        scenario.Queries.Count.ShouldBe(initialRequests + 1);
        var query = scenario.Queries[^1];
        query.ShouldContain("eventId=event-pending", StringComparison.Ordinal);
        query.ShouldContain($"correlationId={RetainedWorkflow}", StringComparison.Ordinal);
        query.ShouldContain("includePublished=true", StringComparison.Ordinal);
        page.FindAll("[role='alert']").ShouldBeEmpty();
        page.Find("tbody").TextContent.ShouldContain(RetainedWorkflow, StringComparison.Ordinal);
    }
}
