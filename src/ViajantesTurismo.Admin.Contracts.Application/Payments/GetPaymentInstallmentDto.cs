namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Contains an immutable installment and its active EUR allocation balance.</summary>
public sealed record GetPaymentInstallmentDto
{
    /// <summary>Gets Id.</summary>
    public required Guid Id
    {
        get; init;
    }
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
    /// <summary>Gets Allocated.</summary>
    public required decimal Allocated
    {
        get; init;
    }
    /// <summary>Gets Outstanding.</summary>
    public required decimal Outstanding
    {
        get; init;
    }
    /// <inheritdoc />
    public override string ToString() => "GetPaymentInstallmentDto [redacted]";
}
