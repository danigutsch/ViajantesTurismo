using ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Contracts;

public sealed class PaymentFinancialRecordRedactionTests
{
    [Fact]
    public void Every_financial_record_keeps_its_money_and_references_out_of_its_text()
    {
        // Arrange
        var history = PaymentFinancialContractExamples.History();

        // Act
        string[] texts =
        [
            history.Schedules[0].ToString(),
            history.Schedules[0].Installments[0].ToString(),
            history.Quotes[0].ToString(),
            history.Receipts[0].ToString(),
            history.Reconciliations[0].ToString(),
            history.Allocations[0].ToString(),
            history.Refunds[0].ToString(),
            history.Reversals[0].ToString(),
        ];

        // Assert
        texts.ShouldBe(
        [
            "GetPaymentScheduleDto [redacted]",
            "GetPaymentInstallmentDto [redacted]",
            "GetPaymentQuoteDto [redacted]",
            "GetBookingReceiptDto [redacted]",
            "GetReceiptReconciliationDto [redacted]",
            "GetPaymentAllocationDto [redacted]",
            "GetPaymentRefundDto [redacted]",
            "GetFinancialReversalDto [redacted]",
        ]);
    }

    [Fact]
    public async Task A_projected_payment_instruction_keeps_its_recipient_and_amounts_out_of_its_text()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var snapshot = await scenario.Snapshot(documentId, ct);
        var projected = await scenario.Workflow.GetById(documentId, ct);

        // Act
        var text = projected.ShouldNotBeNull().ToString();

        // Assert
        text.ShouldBe("GetPaymentInstructionDto [redacted]");
        text.ShouldNotContain(snapshot.Terms.Reference, StringComparison.Ordinal);
    }
}
