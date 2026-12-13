using SharedKernel.BuildingBlocks;
using SharedKernel.Domain;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Tours;

/// <summary>The one set of company-wide choices for new tours.</summary>
public sealed class TourSettings : IEntity<Guid>
{
    /// <summary>The identifier of the settings, which is the same in every installation.</summary>
    public static readonly Guid SettingsId = Guid.Parse("01938a6e-0000-7000-8000-000000000002");

    private TourSettings()
    {
    }

    /// <summary>Gets the currency a new tour starts with until the company chooses another.</summary>
    public static Currency InitialDefaultCurrency => Currency.Eur;

    /// <summary>Gets the identifier of the settings.</summary>
    public Guid Id { get; private init; } = SettingsId;

    /// <summary>Gets the version of the settings, which every stored change raises.</summary>
    public long Version { get; private set; } = 1;

    /// <summary>Gets the currency a new tour starts with. A tour keeps the currency it was created with.</summary>
    public Currency DefaultCurrency { get; private set; } = InitialDefaultCurrency;

    /// <summary>Creates the settings with their initial values.</summary>
    /// <returns>The settings.</returns>
    public static TourSettings Create() => new();

    /// <summary>Chooses the currency a new tour starts with.</summary>
    /// <param name="currency">A currency a tour can be priced in.</param>
    /// <returns>Success, or a validation failure when no tour can be priced in the currency.</returns>
    public Result ChooseDefaultCurrency(Currency currency)
    {
        if (!FinancialCurrencies.IsSupported(currency))
        {
            return TourErrors.InvalidDefaultCurrency();
        }

        DefaultCurrency = currency;
        return Result.Ok();
    }
}
