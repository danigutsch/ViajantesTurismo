using SharedKernel.Domain;
using SharedKernel.Results;
using SharedKernel.InputNormalization;

namespace ViajantesTurismo.Admin.Domain.Tours;

/// <summary>
/// Represents a discount applied to a booking.
/// Value object that encapsulates discount type, amount, and reason.
/// A discount that lowers the price needs a reason as its audit trail; a stored discount may lack one when the
/// reason was erased or the booking predates the rule, because persistence rehydrates it without <see cref="Create"/>.
/// </summary>
public sealed class Discount : ValueObject
{
    private Discount(DiscountType type, decimal amount, string? reason)
    {
        Type = type;
        Amount = amount;
        Reason = reason;
    }

    /// <summary>
    /// Gets the type of discount (Percentage or Absolute).
    /// </summary>
    public DiscountType Type
    {
        get;
    }

    /// <summary>
    /// Gets the discount amount.
    /// For Percentage: value between 0 and 100 with at most two decimals (e.g. 15 = 15%).
    /// For Absolute: the fixed amount in the booking currency.
    /// </summary>
    public decimal Amount
    {
        get;
    }

    /// <summary>
    /// Gets the reason for the discount (e.g. "Early bird discount", "VIP customer"), or <see langword="null"/> when
    /// the discount lowers nothing or its reason was erased.
    /// </summary>
    public string? Reason
    {
        get; private init;
    }

    /// <summary>
    /// Calculates the discount amount based on the subtotal and discount type. A percentage is rounded to whole cents.
    /// </summary>
    /// <param name="subtotal">The subtotal before discount.</param>
    /// <returns>The calculated discount amount to subtract from the subtotal.</returns>
    public decimal CalculateDiscountAmount(decimal subtotal)
    {
        return Type switch
        {
            DiscountType.None => 0m,
            DiscountType.Percentage => NumericSanitizer.SanitizePrice(subtotal * (Amount / 100m)),
            DiscountType.Absolute => Amount,
            _ => throw new InvalidOperationException($"Invalid discount type: {Type}")
        };
    }

    /// <summary>
    /// Creates a new discount with validation.
    /// If the type is None, returns a discount with amount 0.
    /// </summary>
    /// <param name="type">The discount type (None, Percentage, or Absolute).</param>
    /// <param name="amount">The discount amount.</param>
    /// <param name="reason">The reason for the discount; required when the discount lowers the price.</param>
    /// <returns>A Result containing the Discount if validation succeeds, or errors if validation fails.</returns>
    public static Result<Discount> Create(
        DiscountType type,
        decimal amount,
        string? reason)
    {
        if (type == DiscountType.None)
        {
            return Result.Ok(new Discount(DiscountType.None, 0m, null));
        }

        var sanitizedAmount = NumericSanitizer.SanitizePrice(amount);
        var sanitizedReason = StringSanitizer.SanitizeNotes(reason);

        var errors = new ValidationErrors();

        if (!Enum.IsDefined(type))
        {
            errors.Add(DiscountErrors.InvalidDiscountType(type));
        }

        if (sanitizedAmount < 0)
        {
            errors.Add(DiscountErrors.NegativeDiscountAmount());
        }

        if (type == DiscountType.Percentage && sanitizedAmount > AdminDomainLimits.MaxDiscountPercentage)
        {
            errors.Add(DiscountErrors.PercentageExceedsMaximum());
        }

        if (type == DiscountType.Percentage && decimal.Round(amount, AdminDomainLimits.MaxDiscountPercentageDecimals) != amount)
        {
            errors.Add(DiscountErrors.PercentageTooPrecise());
        }

        AddReasonErrors(errors, sanitizedAmount, sanitizedReason);

        if (errors.HasErrors)
        {
            return errors.ToResult<Discount>();
        }

        return Result.Ok(new Discount(type, sanitizedAmount, sanitizedReason));
    }

    private static void AddReasonErrors(ValidationErrors errors, decimal amount, string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            if (amount > 0)
            {
                errors.Add(DiscountErrors.ReasonRequired());
            }
        }
        else
        {
            if (reason.Length < AdminDomainLimits.MinDiscountReasonLength)
            {
                errors.Add(DiscountErrors.ReasonTooShort(AdminDomainLimits.MinDiscountReasonLength, reason.Length));
            }
            else if (reason.Length > AdminDomainLimits.MaxDiscountReasonLength)
            {
                errors.Add(DiscountErrors.ReasonTooLong(AdminDomainLimits.MaxDiscountReasonLength, reason.Length));
            }
        }
    }

    /// <summary>Returns the same discount without its free-text reason.</summary>
    /// <returns>The discount with the same type and amount and no reason.</returns>
    internal Discount WithoutReason() => new(Type, Amount, null);

    /// <inheritdoc />
    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Type;
        yield return Amount;
        yield return Reason;
    }
}
