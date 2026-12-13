using SharedKernel.BuildingBlocks;

namespace ViajantesTurismo.Admin.Domain;

/// <summary>Names the subset of ISO 4217 currencies the Admin domain accepts for tours and payments.</summary>
public static class FinancialCurrencies
{
    /// <summary>Determines whether a currency is BRL, EUR or USD, the currencies that can price a tour and settle its payments.</summary>
    /// <param name="currency">The currency to check.</param>
    /// <returns><see langword="true"/> when the currency is BRL, EUR or USD.</returns>
    public static bool IsSupported(Currency? currency) => currency == Currency.Brl || currency == Currency.Eur || currency == Currency.Usd;
}
