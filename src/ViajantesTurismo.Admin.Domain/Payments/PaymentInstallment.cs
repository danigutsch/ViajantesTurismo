using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Payments;

/// <summary>An immutable, positive installment in the tour's currency with a civil calendar due date.</summary>
public sealed class PaymentInstallment
{
    private PaymentInstallment(Guid id, decimal amount, DateOnly dueDate)
    {
        Id = id;
        Amount = amount;
        DueDate = dueDate;
    }
    /// <summary>Gets the immutable allocation target identifier.</summary>
    public Guid Id
    {
        get;
    }
    /// <summary>Gets the positive amount in the tour's currency.</summary>
    public decimal Amount
    {
        get;
    }
    /// <summary>Gets the calendar due date, independent of quote-expiry instants.</summary>
    public DateOnly DueDate
    {
        get;
    }
    /// <summary>Creates one validated installment.</summary>
    public static Result<PaymentInstallment> Create(decimal amount, DateOnly dueDate) =>
        amount <= 0 || decimal.Round(amount, 2) != amount || dueDate == default
            ? FinancialErrors.Invalid("installment").ConvertError<PaymentInstallment>()
            : Result.Ok(new PaymentInstallment(Guid.CreateVersion7(), amount, dueDate));

    /// <summary>Rebuilds an installment from stored values without regenerating its identifier.</summary>
    internal static PaymentInstallment Restore(Guid id, decimal amount, DateOnly dueDate) => new(id, amount, dueDate);
}
