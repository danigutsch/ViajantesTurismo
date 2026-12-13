namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Defines an exact positive installment in the tour's currency and its calendar due date.</summary>
public sealed record PaymentInstallmentDto
{
    /// <summary>Gets Amount.</summary>
    public required decimal Amount
    {
        get; init;
    }
    /// <summary>Gets DueDate.</summary>
    public required DateOnly DueDate
    {
        get; init;
    }
    /// <inheritdoc />
    public override string ToString() => "PaymentInstallmentDto [redacted]";
}
