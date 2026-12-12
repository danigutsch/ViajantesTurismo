using SharedKernel.Mediator.Transactions;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents.Maintenance;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents.Maintenance;

public sealed class ControlDocumentMaintenanceCommandHandlerTests
{
    [Theory]
    [InlineData(DocumentMaintenanceControlAction.Pause)]
    [InlineData(DocumentMaintenanceControlAction.Resume)]
    [InlineData(DocumentMaintenanceControlAction.Trigger)]
    public async Task Handle_applies_a_confirmed_control_without_a_failed_run_using_the_trimmed_reason(
        DocumentMaintenanceControlAction action)
    {
        // Arrange
        var store = new RecordingDocumentMaintenanceControlStore(Result.Ok());
        var handler = new ControlDocumentMaintenanceCommandHandler(store);
        var command = DocumentMaintenanceControlTestData.Command(
            action,
            DocumentMaintenanceControlTestData.ConfirmedInput() with
            {
                Reason = "  Storage is nearly full  "
            });

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var (appliedCommand, appliedReason) = store.Applied.ShouldHaveSingleItem();
        appliedCommand.ShouldBeSameAs(command);
        appliedReason.ShouldBe("Storage is nearly full");
    }

    [Fact]
    public async Task Handle_applies_a_retry_that_names_the_failed_run()
    {
        // Arrange
        var store = new RecordingDocumentMaintenanceControlStore(Result.Ok());
        var handler = new ControlDocumentMaintenanceCommandHandler(store);
        var command = DocumentMaintenanceControlTestData.Command(
            DocumentMaintenanceControlAction.Retry,
            DocumentMaintenanceControlTestData.ConfirmedInput(DocumentMaintenanceControlTestData.FailedRunId));

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        store.Applied.ShouldHaveSingleItem().Command.Input.FailedRunId
            .ShouldBe(DocumentMaintenanceControlTestData.FailedRunId);
    }

    [Fact]
    public async Task Handle_returns_the_outcome_of_the_store()
    {
        // Arrange
        var conflict = Result.Conflict(detail: "The request ID was already used for another control.");
        var store = new RecordingDocumentMaintenanceControlStore(conflict);
        var handler = new ControlDocumentMaintenanceCommandHandler(store);
        var command = DocumentMaintenanceControlTestData.Command(
            DocumentMaintenanceControlAction.Pause,
            DocumentMaintenanceControlTestData.ConfirmedInput());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(conflict);
        store.Applied.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData((DocumentMaintenanceJob)99, DocumentMaintenanceControlAction.Pause)]
    [InlineData(DocumentMaintenanceJob.Drafts, (DocumentMaintenanceControlAction)99)]
    public async Task Handle_returns_not_found_without_applying_an_unknown_job_or_action(
        DocumentMaintenanceJob job,
        DocumentMaintenanceControlAction action)
    {
        // Arrange
        var store = new RecordingDocumentMaintenanceControlStore(Result.Ok());
        var handler = new ControlDocumentMaintenanceCommandHandler(store);
        var command = new ControlDocumentMaintenanceCommand(
            job,
            action,
            DocumentMaintenanceControlTestData.ConfirmedInput(),
            DocumentMaintenanceControlTestData.ActorId);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        store.Applied.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("contains\0a null character")]
    public async Task Handle_rejects_a_missing_or_unsafe_reason_without_applying(string? reason)
    {
        // Arrange
        var store = new RecordingDocumentMaintenanceControlStore(Result.Ok());
        var handler = new ControlDocumentMaintenanceCommandHandler(store);
        var command = DocumentMaintenanceControlTestData.Command(
            DocumentMaintenanceControlAction.Pause,
            DocumentMaintenanceControlTestData.ConfirmedInput() with
            {
                Reason = reason
            });

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        store.Applied.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task Handle_accepts_a_reason_only_up_to_the_length_limit(int excess, bool accepted)
    {
        // Arrange
        var store = new RecordingDocumentMaintenanceControlStore(Result.Ok());
        var handler = new ControlDocumentMaintenanceCommandHandler(store);
        var reason = new string('r', ContractConstants.MaxDocumentMaintenanceControlReasonLength + excess);
        var command = DocumentMaintenanceControlTestData.Command(
            DocumentMaintenanceControlAction.Pause,
            DocumentMaintenanceControlTestData.ConfirmedInput() with
            {
                Reason = reason
            });

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBe(accepted);
        store.Applied.Count.ShouldBe(accepted ? 1 : 0);
    }

    [Fact]
    public async Task Handle_rejects_an_unconfirmed_control_without_applying()
    {
        // Arrange
        var store = new RecordingDocumentMaintenanceControlStore(Result.Ok());
        var handler = new ControlDocumentMaintenanceCommandHandler(store);
        var command = DocumentMaintenanceControlTestData.Command(
            DocumentMaintenanceControlAction.Pause,
            DocumentMaintenanceControlTestData.ConfirmedInput() with
            {
                Confirmed = false
            });

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        store.Applied.ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_rejects_an_empty_request_ID_without_applying()
    {
        // Arrange
        var store = new RecordingDocumentMaintenanceControlStore(Result.Ok());
        var handler = new ControlDocumentMaintenanceCommandHandler(store);
        var command = DocumentMaintenanceControlTestData.Command(
            DocumentMaintenanceControlAction.Pause,
            DocumentMaintenanceControlTestData.ConfirmedInput() with
            {
                RequestId = Guid.Empty
            });

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        store.Applied.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Handle_rejects_a_blank_actor_without_applying(string actorId)
    {
        // Arrange
        var store = new RecordingDocumentMaintenanceControlStore(Result.Ok());
        var handler = new ControlDocumentMaintenanceCommandHandler(store);
        var command = DocumentMaintenanceControlTestData.Command(
            DocumentMaintenanceControlAction.Pause,
            DocumentMaintenanceControlTestData.ConfirmedInput(),
            actorId);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        store.Applied.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task Handle_accepts_an_actor_only_up_to_the_audit_length_limit(int excess, bool accepted)
    {
        // Arrange
        var store = new RecordingDocumentMaintenanceControlStore(Result.Ok());
        var handler = new ControlDocumentMaintenanceCommandHandler(store);
        var command = DocumentMaintenanceControlTestData.Command(
            DocumentMaintenanceControlAction.Pause,
            DocumentMaintenanceControlTestData.ConfirmedInput(),
            new string('a', DocumentAuditLimits.MaxActorIdLength + excess));

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBe(accepted);
        store.Applied.Count.ShouldBe(accepted ? 1 : 0);
    }

    [Theory]
    [InlineData(DocumentMaintenanceControlAction.Retry, false, false)]
    [InlineData(DocumentMaintenanceControlAction.Retry, true, true)]
    [InlineData(DocumentMaintenanceControlAction.Pause, true, false)]
    [InlineData(DocumentMaintenanceControlAction.Trigger, true, false)]
    public async Task Handle_rejects_a_target_that_does_not_match_the_action(
        DocumentMaintenanceControlAction action,
        bool namesRun,
        bool emptyRun)
    {
        // Arrange
        var store = new RecordingDocumentMaintenanceControlStore(Result.Ok());
        var handler = new ControlDocumentMaintenanceCommandHandler(store);
        Guid? failedRunId = namesRun
            ? emptyRun ? Guid.Empty : DocumentMaintenanceControlTestData.FailedRunId
            : null;
        var command = DocumentMaintenanceControlTestData.Command(
            action,
            DocumentMaintenanceControlTestData.ConfirmedInput(failedRunId));

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        store.Applied.ShouldBeEmpty();
    }

    [Fact]
    public void Command_locks_on_its_request_ID_and_redacts_its_text()
    {
        // Arrange
        var command = DocumentMaintenanceControlTestData.Command(
            DocumentMaintenanceControlAction.Pause,
            DocumentMaintenanceControlTestData.ConfirmedInput() with
            {
                Reason = "Private operator reason"
            });

        // Act
        var locks = ((ITransactionLockDeclaration)command).TransactionLocks;
        var text = command.ToString();
        var inputText = command.Input.ToString();

        // Assert
        locks.ShouldHaveSingleItem().ShouldBe(
            $"admin:document-maintenance-control:{DocumentMaintenanceControlTestData.RequestId:N}");
        text.ShouldBe("ControlDocumentMaintenanceCommand [redacted]");
        inputText.ShouldBe("CreateDocumentMaintenanceControlDto [redacted]");
    }
}
