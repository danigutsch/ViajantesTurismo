using SharedKernel.DocumentWorkflow;
using System.Text;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>
/// Protects BRL instructions bound to an agreed FX quote: eligibility is rechecked at every step, so an expiring quote stops finalization and release.
/// </summary>
/// <remarks>
/// The mid-operation tests advance the clock by one minute per read. They depend on the order in which the workflow reads the clock:
/// idempotency claim, first eligibility check, decision instant, second eligibility check, sealing instant, final eligibility check.
/// </remarks>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class PaymentInstructionQuoteExpiryTests
{
    [Fact]
    public async Task A_quoted_instruction_is_finalized_with_the_converted_amount_the_quote_and_the_pix_key()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var expiresAt = PaymentScenario.Now.AddHours(1);
        var installment = scenario.Payments.ApproveSchedule();
        var quote = scenario.ApproveQuote(expiresAt);
        var documentId = await scenario.GenerateInstruction(scenario.AddVerifiedPixAccount(), installment, quote, ct);

        // Act
        await scenario.ApproveAndFinalize(documentId, ct);

        // Assert
        var instruction = await scenario.Workflow.GetById(documentId, ct);
        var projected = instruction.ShouldNotBeNull();
        projected.SettlementCurrency.ShouldBe("BRL");
        projected.ObligationAmount.ShouldBe(100m);
        projected.SettlementAmount.ShouldBe(500m);
        projected.QuoteExpiresAt.ShouldBe(expiresAt);
        projected.Eligible.ShouldBeTrue();
        var content = await scenario.Documents.ReadFinalizedArtifactContent(documentId, ct);
        var html = Encoding.UTF8.GetString(content.ShouldNotBeNull().Span);
        html.ShouldContain("500.00 BRL", StringComparison.Ordinal);
        html.ShouldContain("Agreed BRL per EUR", StringComparison.Ordinal);
        html.ShouldContain("bank / quote-1", StringComparison.Ordinal);
        html.ShouldContain("Pix key type", StringComparison.Ordinal);
        html.ShouldContain("payment@example.com", StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_approved_instruction_cannot_be_finalized_after_its_quote_expired()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var expiresAt = PaymentScenario.Now.AddHours(1);
        var installment = scenario.Payments.ApproveSchedule();
        var quote = scenario.ApproveQuote(expiresAt);
        var documentId = await scenario.GenerateInstruction(scenario.AddVerifiedPixAccount(), installment, quote, ct);
        await scenario.Approve(documentId, "owner", ct);
        scenario.Clock.CurrentInstant = expiresAt;
        var input = scenario.Change(documentId, FinancialReasonDto.InstructionFinalized);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, "owner", PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Finalized, ct);
        var projected = await scenario.Workflow.GetById(documentId, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.Approved);
        projected.ShouldNotBeNull().Eligible.ShouldBeFalse();
    }

    [Fact]
    public async Task A_quote_that_expires_while_finalization_is_prepared_stops_it_before_the_artifact_is_sealed()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var quote = scenario.ApproveQuote(PaymentScenario.Now.AddMinutes(2));
        var documentId = await scenario.GenerateInstruction(scenario.AddVerifiedPixAccount(), installment, quote, ct);
        await scenario.Approve(documentId, "owner", ct);
        var input = scenario.Change(documentId, FinancialReasonDto.InstructionFinalized);
        scenario.Clock.AutoAdvance = TimeSpan.FromMinutes(1);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, "owner", PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Finalized, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.Approved);
        scenario.DispositionHistory.Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_quote_that_expires_while_the_artifact_is_sealed_leaves_no_finalization_record_or_audit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var quote = scenario.ApproveQuote(PaymentScenario.Now.AddMinutes(4));
        var documentId = await scenario.GenerateInstruction(scenario.AddVerifiedPixAccount(), installment, quote, ct);
        await scenario.Approve(documentId, "owner", ct);
        var input = scenario.Change(documentId, FinancialReasonDto.InstructionFinalized);
        var completedBefore = scenario.IdempotencyStore.CompletedCount;
        scenario.Clock.AutoAdvance = TimeSpan.FromMinutes(1);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, "owner", PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Finalized, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.DispositionHistory.Entries.ShouldBeEmpty();
        scenario.Instructions.Audits.Count(audit => audit.Operation == PaymentInstructionAuditOperation.Finalized).ShouldBe(0);
        scenario.IdempotencyStore.CompletedCount.ShouldBe(completedBefore);
    }

    [Fact]
    public async Task A_quote_that_expires_between_the_download_audit_and_the_release_withholds_the_artifact()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var quote = scenario.ApproveQuote(PaymentScenario.Now.AddSeconds(90));
        var documentId = await scenario.GenerateInstruction(scenario.AddVerifiedPixAccount(), installment, quote, ct);
        await scenario.ApproveAndFinalize(documentId, ct);
        scenario.Clock.AutoAdvance = TimeSpan.FromMinutes(1);

        // Act
        var result = await scenario.Workflow.Download(documentId, "owner", ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
    }
}
