using System.ComponentModel.DataAnnotations;

namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Records a manually agreed exchange quote without approving it.</summary>
public sealed record CreatePaymentQuoteDto
{
    /// <summary>Gets ExpectedVersion.</summary>
    [Range(0, long.MaxValue)]
    public required long ExpectedVersion
    {
        get; init;
    }
    /// <summary>Gets the ISO 4217 code of the currency the quote settles in, which differs from the tour's.</summary>
    [Required]
    [StringLength(3, MinimumLength = 3)]
    public required string SettlementCurrency
    {
        get; init;
    }
    /// <summary>Gets the agreed settlement units per unit of the tour's currency.</summary>
    public required decimal Rate
    {
        get; init;
    }
    /// <summary>Gets Source.</summary>
    [Required]
    [StringLength(128)]
    public required string Source
    {
        get; init;
    }
    /// <summary>Gets Reference.</summary>
    [Required]
    [StringLength(128)]
    public required string Reference
    {
        get; init;
    }
    /// <summary>Gets AgreedAt.</summary>
    public required DateTimeOffset AgreedAt
    {
        get; init;
    }
    /// <summary>Gets ExpiresAt.</summary>
    public required DateTimeOffset ExpiresAt
    {
        get; init;
    }
    /// <summary>Gets ForRefund.</summary>
    public required bool ForRefund
    {
        get; init;
    }
    /// <inheritdoc />
    public override string ToString() => "CreatePaymentQuoteDto [redacted]";
}
