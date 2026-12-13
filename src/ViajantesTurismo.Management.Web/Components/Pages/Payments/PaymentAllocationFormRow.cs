namespace ViajantesTurismo.Management.Web.Components.Pages.Payments;

/// <summary>Holds one explicitly selected credit target in a staff form.</summary>
public sealed class PaymentAllocationFormRow
{
    /// <summary>Gets or sets the selected target.</summary>
    public Guid TargetId { get; set; } = Guid.Empty;
    /// <summary>Gets or sets the exact amount, in the tour's currency, entered by staff.</summary>
    public decimal Amount
    {
        get; set;
    }
    /// <inheritdoc />
    public override string ToString() => "PaymentAllocationFormRow [redacted]";
}
