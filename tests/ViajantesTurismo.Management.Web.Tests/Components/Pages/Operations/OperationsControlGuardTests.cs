using SharedKernel.Testing;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class OperationsControlGuardTests : BunitContext
{
    private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public OperationsControlGuardTests()
    {
        JSInterop.SetupVoid("Blazor._internal.domWrapper.focus", _ => true).SetVoidResult();
    }

    [Fact]
    public async Task A_second_messaging_control_confirmation_while_the_first_is_in_flight_sends_nothing_more()
    {
        // Arrange
        using var scenario = new MessagingControlScenario(this);
        HeldApi.HoldRegistered<IMessagingControlApiClient>(Services, _gate.Task);
        var panel = scenario.OpenPanel(MessagingControlKind.OutboxBody);
        await panel.EnterControlReason("Investigating a stuck delivery.");
        var confirm = MessagingControlScenario.FindButton(panel, "Confirm");
        var first = confirm.ClickAsync();

        // Act
        await confirm.ClickAsync();
        _gate.SetResult();
        await first;

        // Assert
        scenario.Requests.ShouldHaveSingleItem();
        panel.WaitForAssertion(() => panel.FindAll("pre").ShouldHaveSingleItem());
    }

    [Fact]
    public async Task Another_schedule_control_cannot_be_started_while_one_awaits_confirmation()
    {
        // Arrange
        using var scenario = new DocumentMaintenanceScheduleScenario(this, "Admin");
        var panel = scenario.OpenPanel();
        var queue = panel.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Queue a run");
        await panel.Click("Pause schedule");
        var confirmationBefore = panel.Find("fieldset p").TextContent;

        // Act
        await queue.ClickAsync();

        // Assert
        panel.Find("fieldset p").TextContent.ShouldBe(confirmationBefore);
        confirmationBefore.ShouldContain("Pause", StringComparison.OrdinalIgnoreCase);
        scenario.Controls.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_second_schedule_confirmation_while_the_first_is_in_flight_sends_nothing_more()
    {
        // Arrange
        using var scenario = new DocumentMaintenanceScheduleScenario(this, "Admin");
        HeldApi.HoldRegistered<IDocumentMaintenanceControlApiClient>(Services, _gate.Task);
        var panel = scenario.OpenPanel();
        await panel.Click("Pause schedule");
        await panel.EnterReason("Planned maintenance");
        var confirm = panel.FindAll("fieldset button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Confirm control");
        var first = confirm.ClickAsync();

        // Act
        await confirm.ClickAsync();
        _gate.SetResult();
        await first;

        // Assert
        scenario.Controls.ShouldHaveSingleItem();
        panel.WaitForAssertion(() => panel.FindAll("#maintenance-control-reason").ShouldBeEmpty());
    }
}
