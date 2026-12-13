using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Domain.Payments;

public sealed partial class BookingFinancialHistory
{
    /// <summary>Drafts a refund of a receipt.</summary>
    internal Result<Guid> DraftRefund(long expectedVersion, Guid receiptId, decimal originalCashBasis, decimal creditReversed, decimal amountPayable,
        Guid? refundQuoteId, IReadOnlyList<InstallmentAllocation> reversedAllocations, string reference, DateTimeOffset performedAt, string actorId, DateTimeOffset now, decimal? actualSettlement = null)
    {
        ArgumentNullException.ThrowIfNull(reversedAllocations);
        var check = CanChange(expectedVersion, actorId, now);
        if (check.IsFailure)
        {
            return check.ConvertError<Guid>();
        }
        var receipt = _state.Receipts.SingleOrDefault(item => item.Id == receiptId);
        if (receipt is null || Reversed(receiptId) || !ExactCents(originalCashBasis) || originalCashBasis <= 0 || !ExactCents(creditReversed)
            || !ExactCents(amountPayable) || amountPayable <= 0 || !ValidSelections(reversedAllocations) || !ValidReference(reference)
            || performedAt == default || performedAt.Offset != TimeSpan.Zero || performedAt > now || receipt.SettledAt is { } settledAt && performedAt < settledAt)
        {
            return FinancialErrors.Invalid("refund").ConvertError<Guid>();
        }
        var settlement = SettleRefund(receipt, refundQuoteId, originalCashBasis, amountPayable, performedAt);
        if (settlement.IsFailure)
        {
            return settlement.ConvertError<decimal, Guid>();
        }
        var actual = settlement.Value;
        if (actualSettlement is { } evidenced && evidenced != actual)
        {
            return FinancialErrors.Invalid("actualRefundSettlement").ConvertError<Guid>();
        }
        var draft = new PaymentRefundState(Guid.CreateVersion7(), receiptId, originalCashBasis, creditReversed, amountPayable, actual,
            actual - originalCashBasis, refundQuoteId, [.. reversedAllocations.Select(item => item.ExportState())], reference, performedAt, actorId, now, null);
        if (!RefundFits(draft))
        {
            return FinancialErrors.Invalid("refundBalance").ConvertError<Guid>();
        }
        _state = _state with
        {
            Refunds = [.. _state.Refunds, draft]
        };
        Changed(draft.Id, actorId, now, "RefundDrafted", FinancialReason.RefundPerformed, false);
        return Result.Ok(draft.Id);
    }

    /// <summary>Gets the amount to transfer in the currency of the receipt; another currency than that of the tour needs its own refund quote.</summary>
    private Result<decimal> SettleRefund(PaymentReceiptState receipt, Guid? refundQuoteId, decimal originalCashBasis, decimal amountPayable, DateTimeOffset performedAt)
    {
        if (receipt.Currency == Currency)
        {
            return refundQuoteId is null && amountPayable == originalCashBasis
                ? Result.Ok(originalCashBasis)
                : FinancialErrors.Invalid("refundSettlement").ConvertError<decimal>();
        }
        var quote = _state.Quotes.SingleOrDefault(item => item.Id == refundQuoteId);
        if (quote is null || !QuoteMatches(_state, receipt.Currency, refundQuoteId, forRefund: true) || quote.Id == Reconciliation(receipt.Id)?.QuoteId || Withdrawn(quote.Id)
            || !QuoteTerms(quote).IsTimely(performedAt) || receipt.SettledAt is { } receivedAt && quote.AgreedAt < receivedAt)
        {
            return FinancialErrors.Invalid("refundQuote").ConvertError<decimal>();
        }
        var settlement = QuoteTerms(quote).Settle(amountPayable);
        return settlement.IsSuccess && settlement.Value.Amount > 0
            ? Result.Ok(settlement.Value.Amount)
            : FinancialErrors.Invalid("refundSettlement").ConvertError<decimal>();
    }

    /// <summary>Approves a drafted refund.</summary>
    internal Result<Guid> ApproveRefund(long expectedVersion, Guid refundId, FinancialApproval approval, ActiveStaff staffing)
    {
        var check = CanChange(expectedVersion, approval.ActorId, approval.ApprovedAt);
        if (check.IsFailure)
        {
            return check.ConvertError<Guid>();
        }
        var draft = _state.Refunds.SingleOrDefault(item => item.Id == refundId);
        if (draft is null || draft.Approval is not null || approval.Reason != FinancialReason.RefundPerformed || !RefundFits(draft))
        {
            return FinancialErrors.Changed().ConvertError<Guid>();
        }
        if (draft.QuoteId is { } quoteId && (_state.Quotes.SingleOrDefault(item => item.Id == quoteId) is not { Approval: not null, ForRefund: true } quote
            || Withdrawn(quoteId) || ActiveRefunds().Any(item => item.QuoteId == quoteId) || !QuoteTerms(quote).IsTimely(draft.PerformedAt)))
        {
            return FinancialErrors.Unavailable().ConvertError<Guid>();
        }
        var staffed = StaffedApproval(refundId, 1, draft.CreatedBy, draft.CreatedAt, approval, staffing);
        if (staffed.IsFailure)
        {
            return staffed.ConvertError<FinancialApproval, Guid>();
        }
        _state = _state with
        {
            Refunds = [.. _state.Refunds.Select(item => item.Id == refundId ? item with { Approval = Stamp(staffed.Value) } : item)]
        };
        Changed(refundId, approval.ActorId, approval.ApprovedAt, "RefundApproved", approval.Reason, draft.CreatedBy == approval.ActorId, staffing.Count);
        return Result.Ok(refundId);
    }

    /// <summary>Approves a correction of an approved refund.</summary>
    internal Result<Guid> CorrectRefund(long expectedVersion, Guid refundId, FinancialApproval approval)
    {
        var check = CanChange(expectedVersion, approval.ActorId, approval.ApprovedAt);
        if (check.IsFailure)
        {
            return check.ConvertError<Guid>();
        }
        var refund = ActiveRefunds().SingleOrDefault(item => item.Id == refundId);
        if (approval.Reason != FinancialReason.RefundRecordError || refund is null)
        {
            return FinancialErrors.Unavailable().ConvertError<Guid>();
        }
        foreach (var restored in refund.ReversedAllocations.GroupBy(item => _state.Allocations.Single(allocation => allocation.Id == item.TargetId).InstallmentId))
        {
            var installment = _state.Schedules.SelectMany(item => item.Installments).Single(item => item.Id == restored.Key);
            if (restored.Sum(item => item.Amount) > installment.Amount - PaidToInstallment(installment.Id))
            {
                return FinancialErrors.Invalid("releaseConflictingAllocationsBeforeRefundCorrection").ConvertError<Guid>();
            }
        }
        var correction = new PaymentRefundCorrectionState(Guid.CreateVersion7(), refundId, Stamp(approval));
        _state = _state with
        {
            RefundCorrections = [.. _state.RefundCorrections, correction]
        };
        Changed(correction.Id, approval.ActorId, approval.ApprovedAt, "RefundRecordCorrected", approval.Reason, false);
        return Result.Ok(correction.Id);
    }

    private IEnumerable<PaymentRefundState> ActiveRefunds() => _state.Refunds.Where(item => item.Approval is not null && !_state.RefundCorrections.Any(correction => correction.RefundId == item.Id));
    private bool RefundFits(PaymentRefundState refund)
    {
        var receipt = _state.Receipts.SingleOrDefault(item => item.Id == refund.ReceiptId);
        if (receipt is null || Reversed(receipt.Id))
        {
            return false;
        }
        var active = ActiveRefunds().Where(item => item.ReceiptId == receipt.Id).ToArray();
        if (refund.OriginalCashBasis > receipt.Gross - active.Sum(item => item.OriginalCashBasis)
            || refund.CreditReversed > ApprovedCredit(receipt.Id) - active.Sum(item => item.CreditReversed))
        {
            return false;
        }
        var extraCash = Math.Max(0, refund.OriginalCashBasis - NominalCash(receipt.Id, refund.CreditReversed));
        var rateId = Reconciliation(receipt.Id)?.QuoteId ?? refund.QuoteId;
        var rate = rateId is { } id ? _state.Quotes.Single(item => item.Id == id).Rate : 1m;
        if (rate < 1 && extraCash > decimal.MaxValue * rate)
        {
            return false;
        }
        var extraCreditLimit = decimal.Round(extraCash / rate, 2, MidpointRounding.AwayFromZero);
        if (refund.AmountPayable - refund.CreditReversed > extraCreditLimit)
        {
            return false;
        }
        if (refund.AmountPayable < refund.CreditReversed
            || Math.Max(0, refund.OriginalCashBasis - NominalCash(receipt.Id, refund.CreditReversed)) > UncreditedRefundableCash(receipt.Id))
        {
            return false;
        }
        decimal selected = 0;
        foreach (var item in refund.ReversedAllocations)
        {
            var allocation = _state.Allocations.SingleOrDefault(allocation => allocation.Id == item.TargetId && allocation.ReceiptId == receipt.Id);
            if (allocation is null || item.Amount > NetAllocation(allocation) || item.Amount > refund.CreditReversed - selected)
            {
                return false;
            }
            selected += item.Amount;
        }
        var reversesOnlyUnappliedExcess = refund.CreditReversed - selected <= AvailableCredit(receipt.Id);
        return reversesOnlyUnappliedExcess;
    }
}
