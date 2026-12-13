using System.ComponentModel.DataAnnotations;

namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Changes the company-wide choices for new tours.</summary>
public sealed record UpdateTourSettingsDto
{
    /// <summary>Gets the ISO 4217 code, BRL, EUR or USD, of the currency a new tour starts with.</summary>
    [Required]
    public required string DefaultCurrency
    {
        get; init;
    }
}
