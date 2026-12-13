using SharedKernel.BuildingBlocks;
using SharedKernel.Domain;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Payments;

/// <summary>A manually agreed exchange rate from the currency a booking owes into another settlement currency, with explicit evidence and expiry, never an informational public rate.</summary>
public sealed class AgreedFxQuote : ValueObject
{
    private AgreedFxQuote(Currency settlementCurrency, decimal rate, string source, string reference, DateTimeOffset agreedAt, DateTimeOffset expiresAt)
    {
        SettlementCurrency = settlementCurrency;
        Rate = rate;
        Source = source;
        Reference = reference;
        AgreedAt = agreedAt;
        ExpiresAt = expiresAt;
    }
    /// <summary>Gets the currency the quote settles in.</summary>
    public Currency SettlementCurrency
    {
        get;
    }

    /// <summary>Gets the agreed settlement units per unit of the currency the booking owes.</summary>
    public decimal Rate
    {
        get;
    }
    /// <summary>Gets the agreed quote source.</summary>
    public string Source
    {
        get;
    }
    /// <summary>Gets the evidence reference.</summary>
    public string Reference
    {
        get;
    }
    /// <summary>Gets the evidenced UTC agreement instant.</summary>
    public DateTimeOffset AgreedAt
    {
        get;
    }
    /// <summary>Gets the exclusive expiry instant.</summary>
    public DateTimeOffset ExpiresAt
    {
        get;
    }
    /// <summary>Validates agreed terms independently of approval.</summary>
    public static Result<AgreedFxQuote> Create(Currency settlementCurrency, decimal rate, string source, string reference, DateTimeOffset agreedAt, DateTimeOffset expiresAt, DateTimeOffset now)
    {
        if (!FinancialCurrencies.IsSupported(settlementCurrency) || rate <= 0 || decimal.Round(rate, 8) != rate || !Evidence(source) || !Evidence(reference)
            || agreedAt == default || agreedAt.Offset != TimeSpan.Zero || expiresAt.Offset != TimeSpan.Zero || now.Offset != TimeSpan.Zero
            || agreedAt > now || expiresAt <= agreedAt)
        {
            return FinancialErrors.Invalid("quote").ConvertError<AgreedFxQuote>();
        }
        return Result.Ok(new AgreedFxQuote(settlementCurrency, rate, source, reference, agreedAt, expiresAt));
    }
    /// <summary>Tests validity at a controlled instant; expiry is exclusive.</summary>
    public bool IsTimely(DateTimeOffset instant) => instant >= AgreedAt && instant < ExpiresAt;
    /// <summary>Converts an owed amount into the settlement currency, rounded to cents with midpoint away from zero.</summary>
    public Result<PaymentMoney> Settle(decimal owedAmount)
    {
        if (owedAmount < 0 || decimal.Round(owedAmount, 2) != owedAmount || Rate > 1 && owedAmount > decimal.MaxValue / Rate)
        {
            return FinancialErrors.Invalid("settlement").ConvertError<PaymentMoney>();
        }
        return PaymentMoney.Create(decimal.Round(owedAmount * Rate, 2, MidpointRounding.AwayFromZero), SettlementCurrency);
    }
    /// <inheritdoc />
    public override string ToString() => "AgreedFxQuote [redacted]";
    /// <inheritdoc />
    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return SettlementCurrency;
        yield return Rate;
        yield return Source;
        yield return Reference;
        yield return AgreedAt;
        yield return ExpiresAt;
    }
    private static bool Evidence(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 128 && value == value.Trim() && !value.Any(char.IsControl);
}
