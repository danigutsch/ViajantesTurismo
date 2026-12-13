using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Protects fail-closed instruction handling when the booking, the recipient account or the replaced revision is no longer what the request assumes.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class PaymentInstructionSourceLossTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task An_instruction_whose_booking_or_recipient_account_can_no_longer_be_loaded_cannot_be_approved(bool tourGone, bool accountGone)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var tours = tourGone ? new FakeTourStore() : scenario.Tours;
        var accounts = accountGone ? new InMemoryPaymentAccountStore() : scenario.Accounts;
        var workflow = new PaymentInstructionWorkflow(
            scenario.Sender, scenario.Idempotency, scenario.Instructions, accounts, scenario.Documents, scenario.Queries, tours,
            scenario.UnitOfWork, scenario.Clock, scenario.Staffing, scenario.DispositionHistory);
        var command = new ApprovePaymentInstructionsCommand(
            await scenario.Target(documentId, ct), scenario.Change(documentId, FinancialReasonDto.InstructionApproved), "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await new ApprovePaymentInstructionsCommandHandler(workflow).Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
        scenario.Instructions.Audits.ShouldHaveSingleItem().Operation.ShouldBe(PaymentInstructionAuditOperation.Generated);
    }

    [Fact]
    public async Task Regenerating_from_a_revision_that_was_already_replaced_is_refused_and_adds_no_revision()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var account = scenario.AddVerifiedAccount();
        var first = await scenario.GenerateInstruction(account, installment, quoteId: null, ct);
        var regenerate = new GeneratePaymentInstructionsCommand(scenario.BookingId, first,
            scenario.GenerateInput(account, [installment.Id], expectedDocumentVersion: scenario.DocumentVersion(first)), "owner", PaymentApplicationInputs.Key());
        var second = await scenario.GenerateHandler().Handle(regenerate, ct);
        var again = new GeneratePaymentInstructionsCommand(scenario.BookingId, first,
            scenario.GenerateInput(account, [installment.Id], expectedDocumentVersion: scenario.DocumentVersion(first)), "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await scenario.GenerateHandler().Handle(again, ct);

        // Assert
        second.IsSuccess.ShouldBeTrue();
        result.IsFailure.ShouldBeTrue();
        scenario.Document(first).Lineage.Revisions.Count.ShouldBe(2);
        scenario.Instructions.Audits.Count(audit => audit.Operation == PaymentInstructionAuditOperation.Generated).ShouldBe(2);
    }

    [Fact]
    public async Task Regeneration_cannot_replace_an_instruction_that_belongs_to_another_booking()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var other = new PaymentApplicationScenario();
        var foreign = await other.GenerateEuroInstruction(ct);
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var account = scenario.AddVerifiedAccount();
        scenario.Documents.Add(other.Document(foreign));
        var command = new GeneratePaymentInstructionsCommand(scenario.BookingId, foreign,
            scenario.GenerateInput(account, [installment.Id], expectedDocumentVersion: other.DocumentVersion(foreign)), "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await scenario.GenerateHandler().Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        other.Document(foreign).Lineage.Revisions.ShouldHaveSingleItem();
        scenario.Instructions.Audits.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(FinancialReasonDto.ExcessReceipt)]
    [InlineData(FinancialReasonDto.ExactReceipt)]
    public async Task A_reconciliation_of_a_booking_without_financial_history_credits_nothing(FinancialReasonDto reason)
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var handler = new ApproveBookingReceiptReconciliationCommandHandler(
            scenario.BookingOperations, scenario.Clock, scenario.Instructions, scenario.Calendar, scenario.Staffing);
        var command = new ApproveBookingReceiptReconciliationCommand(
            scenario.BookingId, Guid.CreateVersion7(), PaymentApplicationInputs.Approval(0, reason), "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Payments.Booking.FinancialHistory.ShouldBeNull();
        scenario.Histories.SavedBookingIds.ShouldBeEmpty();
    }
}
