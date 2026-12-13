namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Identifies what remains after a fully paid schedule was replaced by new approved terms.</summary>
/// <param name="ReceiptId">The receipt that paid the original schedule.</param>
/// <param name="HistoricalAllocationId">The allocation still pointing at the superseded installment.</param>
/// <param name="ReplacementInstallmentId">The unpaid installment of the replacement schedule.</param>
internal sealed record ReplacedSchedule(Guid ReceiptId, Guid HistoricalAllocationId, Guid ReplacementInstallmentId);
