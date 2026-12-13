namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Describes the company-wide choices for new tours.</summary>
public sealed record GetTourSettingsDto
{
    /// <summary>Gets the ISO 4217 code, BRL, EUR or USD, of the currency a new tour starts with.</summary>
    public required string DefaultCurrency
    {
        get; init;
    }
}
