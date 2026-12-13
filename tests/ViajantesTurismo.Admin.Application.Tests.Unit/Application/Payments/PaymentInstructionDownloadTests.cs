using System.Text;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Protects artifact release: only a finalized, still eligible instruction is downloaded, and every release is audited first.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class PaymentInstructionDownloadTests
{
    [Fact]
    public async Task A_finalized_eligible_instruction_is_released_after_the_download_audit_is_saved()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        await scenario.ApproveAndFinalize(documentId, ct);
        var savesBefore = scenario.UnitOfWork.SaveEntitiesCallCount;

        // Act
        var result = await scenario.Workflow.Download(documentId, "owner", ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var artifact = result.Value;
        artifact.DocumentId.ShouldBe(documentId);
        artifact.BookingId.ShouldBe(scenario.BookingId);
        artifact.Revision.ShouldBe(1);
        artifact.FileName.ShouldBe(scenario.Revision(documentId).Artifact.ShouldNotBeNull().Name);
        var snapshot = await scenario.Snapshot(documentId, ct);
        Encoding.UTF8.GetString(artifact.Content.Span).ShouldContain(snapshot.Terms.Reference, StringComparison.Ordinal);
        var audit = scenario.Instructions.Audits[^1];
        audit.Operation.ShouldBe(PaymentInstructionAuditOperation.Downloaded);
        audit.Reason.ShouldBe(FinancialReason.InstructionDownloaded);
        audit.ActorId.ShouldBe("owner");
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(savesBefore + 1);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task A_download_without_an_authenticated_actor_is_rejected(string? actorId)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        await scenario.ApproveAndFinalize(documentId, ct);

        // Act
        var result = await scenario.Workflow.Download(documentId, actorId, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["actor"]);
        scenario.Sender.Sent.OfType<DownloadPaymentInstructionsCommand>().ShouldBeEmpty();
    }

    [Fact]
    public async Task A_directly_dispatched_download_still_requires_an_authenticated_actor()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        await scenario.ApproveAndFinalize(documentId, ct);
        var command = new DownloadPaymentInstructionsCommand(await scenario.Target(documentId, ct), " ");

        // Act
        var result = await new DownloadPaymentInstructionsCommandHandler(scenario.Workflow).Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        scenario.Instructions.Audits.Count(audit => audit.Operation == PaymentInstructionAuditOperation.Downloaded).ShouldBe(0);
    }

    [Fact]
    public async Task Downloading_an_unknown_instruction_is_not_found()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();

        // Act
        var result = await scenario.Workflow.Download(Guid.CreateVersion7(), "owner", TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        scenario.Sender.Sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_download_command_for_a_revision_that_no_longer_exists_is_not_found()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var target = new PaymentInstructionTarget(Guid.CreateVersion7(), scenario.BookingId, Guid.CreateVersion7(), 1);

        // Act
        var result = await new DownloadPaymentInstructionsCommandHandler(scenario.Workflow)
            .Handle(new DownloadPaymentInstructionsCommand(target, "owner"), TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task An_instruction_that_is_only_approved_has_no_artifact_to_release()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        await scenario.Approve(documentId, "owner", ct);

        // Act
        var result = await scenario.Workflow.Download(documentId, "owner", ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Instructions.Audits.Count(audit => audit.Operation == PaymentInstructionAuditOperation.Downloaded).ShouldBe(0);
    }

    [Fact]
    public async Task A_finalized_instruction_is_withheld_once_its_recipient_account_is_retired()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var account = scenario.AddVerifiedAccount();
        var documentId = await scenario.GenerateInstruction(account, scenario.Payments.ApproveSchedule(), quoteId: null, ct);
        await scenario.ApproveAndFinalize(documentId, ct);
        PaymentApplicationScenario.Retire(account);
        var savesBefore = scenario.UnitOfWork.SaveEntitiesCallCount;

        // Act
        var result = await scenario.Workflow.Download(documentId, "owner", ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Instructions.Audits.Count(audit => audit.Operation == PaymentInstructionAuditOperation.Downloaded).ShouldBe(0);
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(savesBefore);
    }

    [Fact]
    public async Task A_finalized_instruction_whose_stored_artifact_cannot_be_read_is_unavailable_and_not_audited_as_downloaded()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        await scenario.ApproveAndFinalize(documentId, ct);
        scenario.Instructions.ArtifactUnreadable = true;

        // Act
        var result = await scenario.Workflow.Download(documentId, "owner", ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Instructions.Audits.Count(audit => audit.Operation == PaymentInstructionAuditOperation.Downloaded).ShouldBe(0);
    }
}
