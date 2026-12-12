using System.Net;
using Microsoft.AspNetCore.Components;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

[TestScope(TestScope.Component)]
public sealed class MessagingControlPanelFlowTests : BunitContext
{
    private const string Reason = "Investigating a stuck delivery.";

    public MessagingControlPanelFlowTests()
    {
        JSInterop.SetupVoid("Blazor._internal.domWrapper.focus", _ => true).SetVoidResult();
    }

    [Fact]
    public async Task A_body_without_a_recorded_content_type_says_so_and_keeps_the_panel_on_rerender()
    {
        // Arrange
        using var scenario = new MessagingControlScenario(this) { BodyContentType = "null" };
        var panel = Render<MessagingControlPanel>(parameters => parameters
            .Add(item => item.EventId, MessagingControlScenario.EventId)
            .Add(item => item.Kind, MessagingControlKind.CatalogDeliveryBody));

        // Act
        await panel.Find("#messaging-control-reason").InputAsync(new ChangeEventArgs { Value = Reason });
        await MessagingControlScenario.FindButton(panel, "Confirm").ClickAsync();
        panel.Render(parameters => parameters
            .Add(item => item.EventId, MessagingControlScenario.EventId)
            .Add(item => item.Kind, MessagingControlKind.CatalogDeliveryBody));

        // Assert
        var details = panel.FindAll("dd").Select(cell => cell.TextContent).ToArray();
        details.ShouldContain("—");
        panel.FindAll("pre").ShouldHaveSingleItem();
        panel.FindAll("#messaging-control-reason").ShouldBeEmpty();
    }

    [Theory]
    [InlineData(MessagingControlKind.OutboxBody)]
    [InlineData(MessagingControlKind.Export)]
    public async Task A_missing_body_or_export_shows_no_value(MessagingControlKind kind)
    {
        // Arrange
        using var scenario = new MessagingControlScenario(this) { Status = HttpStatusCode.NotFound };
        var panel = Render<MessagingControlPanel>(parameters => parameters
            .Add(item => item.EventId, MessagingControlScenario.EventId)
            .Add(item => item.Kind, kind));

        // Act
        await panel.Find("#messaging-control-reason").InputAsync(new ChangeEventArgs { Value = Reason });
        await MessagingControlScenario.FindButton(panel, "Confirm").ClickAsync();

        // Assert
        panel.FindAll("pre").ShouldBeEmpty();
        panel.FindAll("a[download]").ShouldBeEmpty();
        panel.Find("[role='alert']").TextContent.ShouldContain("could not accept this control", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cancel_closes_the_panel_without_a_request()
    {
        // Arrange
        using var scenario = new MessagingControlScenario(this);
        var closed = 0;
        var panel = Render<MessagingControlPanel>(parameters => parameters
            .Add(item => item.EventId, MessagingControlScenario.EventId)
            .Add(item => item.Kind, MessagingControlKind.Export)
            .Add(item => item.Closed, () => closed++));

        // Act
        await MessagingControlScenario.FindButton(panel, "Cancel").ClickAsync();

        // Assert
        closed.ShouldBe(1);
        scenario.Requests.ShouldBeEmpty();
    }
}
