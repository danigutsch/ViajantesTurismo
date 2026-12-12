using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using SharedKernel.AspNetCore.Authentication.Bff;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;
using ContractConstants = ViajantesTurismo.Admin.Contracts.Application.ContractConstants;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

[TestScope(TestScope.Component)]
public sealed class MessagingControlPanelTests : BunitContext
{
    private const string ReasonSelector = "#messaging-control-reason";
    private const string Reason = "Investigating a stuck delivery.";

    public MessagingControlPanelTests()
    {
        JSInterop.SetupVoid("Blazor._internal.domWrapper.focus", _ => true).SetVoidResult();
    }

    [Fact]
    public async Task The_body_stays_hidden_until_a_sole_admin_confirms_a_reason()
    {
        // Arrange
        using var scenario = new MessagingControlScenario(this);
        var panel = Render<MessagingControlPanel>(parameters => parameters
            .Add(item => item.EventId, MessagingControlScenario.EventId)
            .Add(item => item.Kind, MessagingControlKind.OutboxBody));
        var hiddenBeforeConfirmation = panel.FindAll("pre").Count;

        // Act
        await MessagingControlScenario.FindButton(panel, "Confirm").ClickAsync();
        var missingReason = panel.Find("[role='alert']").TextContent;
        await panel.Find(ReasonSelector).InputAsync(new ChangeEventArgs { Value = $"  {Reason} " });
        await MessagingControlScenario.FindButton(panel, "Confirm").ClickAsync();

        // Assert
        hiddenBeforeConfirmation.ShouldBe(0);
        missingReason.ShouldContain($"up to {ContractConstants.MaxMessagingControlReasonLength} characters", StringComparison.Ordinal);
        var request = scenario.Requests.ShouldHaveSingleItem();
        request.Method.ShouldBe(HttpMethod.Post);
        request.PathAndQuery.ShouldBe("/api/v1/operations/messaging/outbox/event%201%2F%2B/body");
        var body = JsonElement.Parse(request.Body ?? string.Empty);
        var confirmed = body.GetProperty("confirmed").GetBoolean();
        confirmed.ShouldBeTrue();
        var reason = body.GetProperty("reason").GetString();
        reason.ShouldBe(Reason);
        var payload = panel.Find("pre").TextContent;
        payload.ShouldBe("""{"tourName":"synthetic-body"}""");
        panel.Markup.ShouldContain("application/json", StringComparison.Ordinal);
        panel.FindAll(ReasonSelector).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_confirmed_delivery_body_uses_the_catalog_delivery_route()
    {
        // Arrange
        using var scenario = new MessagingControlScenario(this);
        var panel = Render<MessagingControlPanel>(parameters => parameters
            .Add(item => item.EventId, MessagingControlScenario.EventId)
            .Add(item => item.Kind, MessagingControlKind.CatalogDeliveryBody));

        // Act
        await panel.Find(ReasonSelector).InputAsync(new ChangeEventArgs { Value = Reason });
        await MessagingControlScenario.FindButton(panel, "Confirm").ClickAsync();

        // Assert
        var request = scenario.Requests.ShouldHaveSingleItem();
        request.PathAndQuery.ShouldBe("/api/v1/operations/messaging/catalog-delivery/event%201%2F%2B/body");
        panel.FindAll("pre").ShouldHaveSingleItem();
    }

    [Fact]
    public async Task A_confirmed_export_offers_a_metadata_only_JSON_download()
    {
        // Arrange
        using var scenario = new MessagingControlScenario(this);
        var panel = Render<MessagingControlPanel>(parameters => parameters
            .Add(item => item.EventId, MessagingControlScenario.EventId)
            .Add(item => item.Kind, MessagingControlKind.Export));

        // Act
        await panel.Find(ReasonSelector).InputAsync(new ChangeEventArgs { Value = Reason });
        await MessagingControlScenario.FindButton(panel, "Confirm").ClickAsync();

        // Assert
        var request = scenario.Requests.ShouldHaveSingleItem();
        request.PathAndQuery.ShouldBe("/api/v1/operations/messaging/events/event%201%2F%2B/export");
        var link = panel.Find("a[download]");
        var fileName = link.GetAttribute("download");
        fileName.ShouldNotBeNull().ShouldEndWith(".json", StringComparison.Ordinal);
        var href = link.GetAttribute("href").ShouldNotBeNull();
        href.ShouldStartWith("data:application/json;base64,", StringComparison.Ordinal);
        var json = Encoding.UTF8.GetString(Convert.FromBase64String(href["data:application/json;base64,".Length..]));
        var export = JsonElement.Parse(json);
        var deliveries = export.GetProperty("catalogDeliveries").GetArrayLength();
        deliveries.ShouldBe(1);
        json.ShouldNotContain("payload", StringComparison.OrdinalIgnoreCase);
        json.ShouldNotContain("error", StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_confirmed_requeue_reports_acceptance_and_refreshes_the_page()
    {
        // Arrange
        using var scenario = new MessagingControlScenario(this);
        var changed = 0;
        var panel = Render<MessagingControlPanel>(parameters => parameters
            .Add(item => item.EventId, MessagingControlScenario.EventId)
            .Add(item => item.Kind, MessagingControlKind.Requeue)
            .Add(item => item.Changed, () => changed++));

        // Act
        await panel.Find(ReasonSelector).InputAsync(new ChangeEventArgs { Value = Reason });
        await MessagingControlScenario.FindButton(panel, "Confirm").ClickAsync();

        // Assert
        var request = scenario.Requests.ShouldHaveSingleItem();
        request.PathAndQuery.ShouldBe("/api/v1/operations/messaging/catalog-delivery/event%201%2F%2B/requeue");
        var status = panel.Find("[role='status']").TextContent;
        status.ShouldContain("Requeue accepted", StringComparison.Ordinal);
        changed.ShouldBe(1);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "unavailable for this session")]
    [InlineData(HttpStatusCode.Conflict, "could not accept this control")]
    [InlineData(HttpStatusCode.NotFound, "could not accept this control")]
    public async Task A_rejected_control_explains_the_outcome_without_server_detail(HttpStatusCode status, string expected)
    {
        // Arrange
        using var scenario = new MessagingControlScenario(this) { Status = status };
        var panel = Render<MessagingControlPanel>(parameters => parameters
            .Add(item => item.EventId, MessagingControlScenario.EventId)
            .Add(item => item.Kind, MessagingControlKind.Requeue));

        // Act
        await panel.Find(ReasonSelector).InputAsync(new ChangeEventArgs { Value = Reason });
        await MessagingControlScenario.FindButton(panel, "Confirm").ClickAsync();

        // Assert
        var alert = panel.Find("[role='alert']").TextContent;
        alert.ShouldContain(expected, StringComparison.Ordinal);
        panel.Markup.ShouldNotContain("synthetic-private-control-detail", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_refused_control_keeps_the_typed_reason()
    {
        // Arrange
        using var scenario = new MessagingControlScenario(this) { Status = HttpStatusCode.Conflict };
        var panel = Render<MessagingControlPanel>(parameters => parameters
            .Add(item => item.EventId, MessagingControlScenario.EventId)
            .Add(item => item.Kind, MessagingControlKind.Requeue));

        // Act
        await panel.Find(ReasonSelector).InputAsync(new ChangeEventArgs { Value = Reason });
        await MessagingControlScenario.FindButton(panel, "Confirm").ClickAsync();

        // Assert
        panel.Find(ReasonSelector).GetAttribute("value").ShouldBe(Reason);
        MessagingControlScenario.FindButton(panel, "Confirm").ShouldNotBeNull();
    }

    [Fact]
    public async Task An_unknown_outcome_resends_the_same_request_identifier()
    {
        // Arrange
        using var scenario = new MessagingControlScenario(this) { NextFailure = new HttpRequestException("synthetic transport failure") };
        var panel = Render<MessagingControlPanel>(parameters => parameters
            .Add(item => item.EventId, MessagingControlScenario.EventId)
            .Add(item => item.Kind, MessagingControlKind.Requeue));

        // Act
        await panel.Find(ReasonSelector).InputAsync(new ChangeEventArgs { Value = Reason });
        await MessagingControlScenario.FindButton(panel, "Confirm").ClickAsync();
        var retry = MessagingControlScenario.FindButton(panel, "Resend same request");
        await retry.ClickAsync();

        // Assert
        scenario.Requests.ShouldHaveCount(2);
        var first = JsonElement.Parse(scenario.Requests[0].Body ?? string.Empty).GetProperty("requestId").GetGuid();
        var second = JsonElement.Parse(scenario.Requests[1].Body ?? string.Empty).GetProperty("requestId").GetGuid();
        second.ShouldBe(first);
        panel.Find("[role='status']").TextContent.ShouldContain("Requeue accepted", StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_expired_session_reports_that_controls_are_unavailable()
    {
        // Arrange
        using var scenario = new MessagingControlScenario(this) { NextFailure = new UserTokenUnavailableException("synthetic-token-failure") };
        var panel = Render<MessagingControlPanel>(parameters => parameters
            .Add(item => item.EventId, MessagingControlScenario.EventId)
            .Add(item => item.Kind, MessagingControlKind.OutboxBody));

        // Act
        await panel.Find(ReasonSelector).InputAsync(new ChangeEventArgs { Value = Reason });
        await MessagingControlScenario.FindButton(panel, "Confirm").ClickAsync();

        // Assert
        panel.Find("[role='alert']").TextContent.ShouldContain("unavailable for this session", StringComparison.Ordinal);
        panel.FindAll("pre").ShouldBeEmpty();
    }
}
