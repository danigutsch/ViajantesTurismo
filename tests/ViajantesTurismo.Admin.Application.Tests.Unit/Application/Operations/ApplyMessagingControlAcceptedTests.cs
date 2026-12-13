using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Operations;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Operations;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
public sealed class ApplyMessagingControlAcceptedTests
{
    [Theory]
    [InlineData("Investigating a stuck delivery.")]
    [InlineData("  Investigating a stuck delivery.  ")]
    public async Task A_confirmed_explained_control_of_an_exact_event_reaches_the_store_once(string reason)
    {
        // Arrange
        var store = new RecordingMessagingControlStore(Result.Ok(MessagingControlResult.Completed));
        var handler = new ApplyMessagingControlCommandHandler(store);
        var command = new ApplyMessagingControlCommand(MessagingControlAction.ReadOutboxBody, "event-1",
            new CreateMessagingControlDto { RequestId = Guid.CreateVersion7(), Confirmed = true, Reason = reason }, "operator-1");

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(MessagingControlResult.Completed);
        store.Calls.ShouldBe(1);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task A_control_without_confirmation_or_without_a_request_ID_never_reaches_the_store(bool confirmed, bool withRequestId)
    {
        // Arrange
        var store = new RecordingMessagingControlStore(Result.Ok(MessagingControlResult.Completed));
        var handler = new ApplyMessagingControlCommandHandler(store);
        var command = new ApplyMessagingControlCommand(MessagingControlAction.ReadOutboxBody, "event-1",
            new CreateMessagingControlDto { RequestId = withRequestId ? Guid.CreateVersion7() : Guid.Empty, Confirmed = confirmed, Reason = "Investigating a stuck delivery." }, "operator-1");

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        store.Calls.ShouldBe(0);
    }
}
