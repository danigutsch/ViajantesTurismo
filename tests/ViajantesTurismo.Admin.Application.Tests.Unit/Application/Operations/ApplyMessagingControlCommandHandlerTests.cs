using SharedKernel.Mediator.Transactions;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Operations;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Operations;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
public sealed class ApplyMessagingControlCommandHandlerTests
{
    private const string Reason = "Investigating a stuck delivery.";

    [Theory]
    [InlineData(null, "event-1", "operator-1")]
    [InlineData("bad\0reason", "event-1", "operator-1")]
    [InlineData(Reason, "event\u0001", "operator-1")]
    [InlineData(Reason, " ", "operator-1")]
    [InlineData(Reason, "event-1", " ")]
    public async Task Invalid_reason_event_or_actor_never_reaches_the_store(string? reason, string eventId, string actorId)
    {
        // Arrange
        var store = new CountingMessagingControlStore();
        var handler = new ApplyMessagingControlCommandHandler(store);
        var command = new ApplyMessagingControlCommand(MessagingControlAction.ReadOutboxBody, eventId,
            new CreateMessagingControlDto { RequestId = Guid.CreateVersion7(), Confirmed = true, Reason = reason }, actorId);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        store.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task An_overlong_actor_or_an_undefined_action_never_reaches_the_store()
    {
        // Arrange
        var store = new CountingMessagingControlStore();
        var handler = new ApplyMessagingControlCommandHandler(store);
        var input = new CreateMessagingControlDto { RequestId = Guid.CreateVersion7(), Confirmed = true, Reason = Reason };
        var ct = TestContext.Current.CancellationToken;

        // Act
        var overlong = await handler.Handle(
            new ApplyMessagingControlCommand(MessagingControlAction.ReadOutboxBody, "event-1", input, new string('a', 129)), ct);
        var undefined = await handler.Handle(
            new ApplyMessagingControlCommand((MessagingControlAction)99, "event-1", input, "operator-1"), ct);

        // Assert
        overlong.Status.ShouldBe(ResultStatus.Invalid);
        undefined.Status.ShouldBe(ResultStatus.NotFound);
        store.Calls.ShouldBe(0);
    }

    [Fact]
    public void Commands_and_results_redact_their_text_and_lock_on_the_request()
    {
        // Arrange
        var requestId = Guid.CreateVersion7();
        var input = new CreateMessagingControlDto { RequestId = requestId, Confirmed = true, Reason = "private reason" };
        var command = new ApplyMessagingControlCommand(MessagingControlAction.ExportDiagnostics, "event-1", input, "operator-1");
        var body = new MessagingBodyDto
        {
            EventId = "event-1",
            EventType = "T",
            DataContentType = null,
            PayloadEncoding = "Json",
            Payload = "private payload",
        };

        // Act
        var locks = ((ITransactionLockDeclaration)command).TransactionLocks;
        string[] texts = [command.ToString(), input.ToString(), body.ToString(), MessagingControlResult.WithBody(body).ToString()];

        // Assert
        locks.ShouldBe([$"admin:messaging-control:{requestId:N}"]);
        texts.ShouldAllSatisfy(text => text.ShouldEndWith("[redacted]", StringComparison.Ordinal));
        texts.ShouldAllSatisfy(text => text.ShouldNotContain("private", StringComparison.Ordinal));
    }
}
