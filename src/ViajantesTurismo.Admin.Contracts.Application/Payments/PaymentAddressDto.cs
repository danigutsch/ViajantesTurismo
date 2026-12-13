using System.ComponentModel.DataAnnotations;
using SharedKernel.BuildingBlocks;

namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Contains a structured postal address that a bank transfer names; never include it in telemetry.</summary>
/// <remarks>Missing parts are reported together with the other details of the account.</remarks>
public sealed record PaymentAddressDto
{
    /// <summary>Gets the street and number.</summary>
    [StringLength(ContractConstants.MaxNameLength)]
    public required string Street
    {
        get; init;
    }
    /// <summary>Gets the city.</summary>
    [StringLength(ContractConstants.MaxNameLength)]
    public required string City
    {
        get; init;
    }
    /// <summary>Gets the state or region; required in the United States.</summary>
    [StringLength(ContractConstants.MaxNameLength)]
    public string? State
    {
        get; init;
    }
    /// <summary>Gets the postal code.</summary>
    [StringLength(PostalAddress.MaxPostalCodeLength)]
    public required string PostalCode
    {
        get; init;
    }
    /// <summary>Gets the ISO 3166-1 alpha-2 country code.</summary>
    [StringLength(2)]
    public required string Country
    {
        get; init;
    }
    /// <inheritdoc />
    public override string ToString() => "PaymentAddressDto [redacted]";
}
