using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Payments;

/// <summary>Protects the fail-closed validation of the shape of stored financial records.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class FinancialStoredHistoryShapeTests
{
    [Theory]
    [InlineData("record-without-an-identifier")]
    [InlineData("terms-numbered-out-of-sequence")]
    [InlineData("terms-approved-for-another-reason")]
    [InlineData("receipt-without-a-payment-date")]
    [InlineData("receipt-of-a-negative-amount")]
    [InlineData("receipt-settled-after-it-was-recorded")]
    [InlineData("receipt-without-a-reference")]
    [InlineData("reconciliation-of-an-unknown-receipt")]
    [InlineData("reconciliation-allocating-more-than-its-credit")]
    [InlineData("reconciliation-allocating-an-unknown-installment")]
    [InlineData("euro-receipt-reconciled-with-a-quote")]
    [InlineData("refund-without-a-creator")]
    [InlineData("refund-of-nothing")]
    [InlineData("refund-paying-nothing")]
    [InlineData("refund-settled-for-nothing")]
    [InlineData("refund-misreporting-its-exchange-difference")]
    [InlineData("withdrawal-of-an-unknown-approval")]
    public void Stored_history_with_a_malformed_record_is_rejected_as_a_whole(string corruption)
    {
        // Arrange
        var state = PaymentStoredStateScenario.Create();
        var terms = state.Schedules[0];
        var quote = state.Quotes[0];
        var receipt = state.Receipts[0];
        var reversedReceipt = state.Receipts[1];
        var reconciliation = state.Reconciliations[0];
        var refund = state.Refunds[0];
        var withdrawal = state.Withdrawals[0];
        var corrupt = corruption switch
        {
            "record-without-an-identifier" => state with { Quotes = [quote with { Id = Guid.Empty }] },
            "terms-numbered-out-of-sequence" => state with { Schedules = [terms with { Number = 2 }] },
            "terms-approved-for-another-reason" => state with { Schedules = [terms with { Approval = terms.Approval.ShouldNotBeNull() with { Reason = FinancialReason.QuoteAgreed } }] },
            "receipt-without-a-payment-date" => state with { Receipts = [receipt with { PaymentDate = default }, reversedReceipt] },
            "receipt-of-a-negative-amount" => state with { Receipts = [receipt with { Gross = -120m }, reversedReceipt] },
            "receipt-settled-after-it-was-recorded" => state with { Receipts = [receipt with { SettledAt = receipt.CreatedAt.AddSeconds(1) }, reversedReceipt] },
            "receipt-without-a-reference" => state with { Receipts = [receipt with { Reference = " " }, reversedReceipt] },
            "reconciliation-of-an-unknown-receipt" => state with { Reconciliations = [reconciliation with { ReceiptId = Guid.CreateVersion7() }] },
            "reconciliation-allocating-more-than-its-credit" => state with { Reconciliations = [reconciliation with { Allocations = [reconciliation.Allocations[0] with { EuroAmount = 120.01m }] }] },
            "reconciliation-allocating-an-unknown-installment" => state with { Reconciliations = [reconciliation with { Allocations = [reconciliation.Allocations[0] with { TargetId = Guid.CreateVersion7() }] }] },
            "euro-receipt-reconciled-with-a-quote" => state with { Reconciliations = [reconciliation with { QuoteId = quote.Id }] },
            "refund-without-a-creator" => state with { Refunds = [refund with { CreatedBy = " " }] },
            "refund-of-nothing" => state with { Refunds = [refund with { OriginalCashBasis = 0m }] },
            "refund-paying-nothing" => state with { Refunds = [refund with { EuroCashPayable = 0m }] },
            "refund-settled-for-nothing" => state with { Refunds = [refund with { ActualSettlement = 0m, FxDifference = -refund.OriginalCashBasis }] },
            "refund-misreporting-its-exchange-difference" => state with { Refunds = [refund with { FxDifference = 1m }] },
            "withdrawal-of-an-unknown-approval" => state with { Withdrawals = [withdrawal with { TargetId = Guid.CreateVersion7() }] },
            _ => throw new ArgumentOutOfRangeException(nameof(corruption))
        };

        // Act
        var restored = BookingFinancialHistory.Restore(corrupt);

        // Assert
        restored.Status.ShouldBe(ResultStatus.Invalid);
        restored.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["storedFinancialHistory"]);
        BookingFinancialHistory.Restore(state).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void A_reconciliation_reports_when_its_receipt_settled_and_an_unknown_one_reports_nothing()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var receipt = scenario.RecordReceipt(100m, 0m, installment);
        var reconciliation = FinancialHistoryTestData.DraftReconciliation(scenario, receipt, 100m, null, FinancialHistoryTestData.Select(installment.Id, 100m));

        // Act
        var settled = scenario.History.GetReconciliationSettlementInstant(reconciliation);
        var unknown = scenario.History.GetReconciliationSettlementInstant(Guid.CreateVersion7());

        // Assert
        settled.ShouldBe(PaymentScenario.Now);
        unknown.ShouldBeNull();
        scenario.History.GetReconciliationInstructionId(Guid.CreateVersion7()).ShouldBeNull();
    }
}
