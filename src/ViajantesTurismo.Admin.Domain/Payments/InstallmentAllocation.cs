using SharedKernel.Domain;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Payments;

/// <summary>A positive credit in the tour's currency explicitly selected for an installment or allocation correction target.</summary>
public sealed class InstallmentAllocation : ValueObject
{
    private InstallmentAllocation(Guid targetId, decimal amount)
    {
        TargetId = targetId;
        Amount = amount;
    }
    /// <summary>Gets the selected opaque target.</summary>
    public Guid TargetId
    {
        get;
    }
    /// <summary>Gets the exact amount.</summary>
    public decimal Amount
    {
        get;
    }
    /// <summary>Validates a selected allocation without silently rounding.</summary>
    public static Result<InstallmentAllocation> Create(Guid targetId, decimal amount) => targetId != Guid.Empty && amount > 0 && decimal.Round(amount, 2) == amount
        ? Result.Ok(new InstallmentAllocation(targetId, amount)) : FinancialErrors.Invalid("allocation").ConvertError<InstallmentAllocation>();
    /// <summary>Exports the selection for persistence.</summary>
    internal PaymentSelectionState ExportState() => new(TargetId, Amount);
    /// <inheritdoc />
    public override string ToString() => "InstallmentAllocation [redacted]";
    /// <inheritdoc />
    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return TargetId;
        yield return Amount;
    }
}
