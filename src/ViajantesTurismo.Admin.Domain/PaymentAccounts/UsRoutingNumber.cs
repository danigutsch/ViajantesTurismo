using SharedKernel.Domain;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.PaymentAccounts;

/// <summary>An ABA routing number with valid syntax and check digit; not proof that a bank uses it or which transfers it receives.</summary>
/// <remarks>
/// A routing number is nine digits whose sum, weighted 3, 7 and 1 in turn, is a multiple of ten. The first two digits are 01 to 12 for
/// Federal Reserve districts, 21 to 32 for thrift institutions and 61 to 72 for electronic transactions. Two more prefixes exist, 00 for
/// the US government and 80 for traveler's checks; both are refused because no account receives a transfer through them.
/// </remarks>
public sealed class UsRoutingNumber : ValueObject
{
    /// <summary>The number of digits.</summary>
    public const int Length = 9;

    private UsRoutingNumber(string value) => Value = value;

    /// <summary>Gets the nine digits. Do not log recipient details.</summary>
    public string Value
    {
        get;
    }

    /// <summary>Creates a routing number from nine ASCII digits without spaces or punctuation.</summary>
    /// <param name="value">The candidate.</param>
    /// <returns>A routing number or an input-independent failure.</returns>
    public static Result<UsRoutingNumber> Create(string? value) =>
        value is { Length: Length } && value.All(char.IsAsciiDigit) && HasAccountPrefix(value) && WeightedSum(value) % 10 == 0
            ? Result.Ok(new UsRoutingNumber(value))
            : Result.Invalid<UsRoutingNumber>(
                detail: "The US routing number is not valid.",
                field: "routingNumber",
                message: "Check the nine digits of the routing number.");

    /// <inheritdoc />
    public override string ToString() => "UsRoutingNumber [redacted]";

    /// <inheritdoc />
    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Value;
    }

    private static bool HasAccountPrefix(string digits) =>
        ((digits[0] - '0') * 10) + digits[1] - '0' is (>= 1 and <= 12) or (>= 21 and <= 32) or (>= 61 and <= 72);

    private static int WeightedSum(string digits)
    {
        ReadOnlySpan<int> weights = [3, 7, 1];
        var sum = 0;
        for (var index = 0; index < digits.Length; index++)
        {
            sum += (digits[index] - '0') * weights[index % weights.Length];
        }

        return sum;
    }
}
