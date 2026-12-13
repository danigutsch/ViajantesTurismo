using SharedKernel.BuildingBlocks;
using SharedKernel.Domain;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.PaymentAccounts;

/// <summary>
/// Contains what a payer needs to send US dollars to a US bank account by ACH, by domestic wire or from abroad; format validation never
/// establishes ownership.
/// </summary>
/// <remarks>
/// Banks may use different routing numbers for ACH and for wires, and a transfer with the wrong one can fail, so each has its own field.
/// Wires also need the name and address of the bank and the address of the recipient.
/// </remarks>
public sealed class UsBankAccount : ValueObject
{
    /// <summary>The longest account number that the ACH network carries.</summary>
    public const int MaxAccountNumberLength = 17;

    private static readonly CountryCode UnitedStates = CountryCode.Create("US").Value;

    private readonly UsBankAccountState _state;

    private UsBankAccount(UsBankAccountState state, PostalAddress bankAddress, PostalAddress recipientAddress)
    {
        _state = state;
        BankAddress = bankAddress;
        RecipientAddress = recipientAddress;
    }

    /// <summary>Gets the sensitive account number. Do not log.</summary>
    public string AccountNumber => _state.AccountNumber!;
    /// <summary>Gets the account type.</summary>
    public UsAccountType AccountType => _state.AccountType;
    /// <summary>Gets the routing number for ACH transfers, or null when the account receives none.</summary>
    public UsRoutingNumber? AchRoutingNumber => _state.AchRoutingNumber is { } value ? UsRoutingNumber.Create(value).Value : null;
    /// <summary>Gets the routing number for domestic wire transfers, or null when the account receives none.</summary>
    public UsRoutingNumber? WireRoutingNumber => _state.WireRoutingNumber is { } value ? UsRoutingNumber.Create(value).Value : null;
    /// <summary>Gets the BIC for transfers from outside the United States, or null when the bank has none.</summary>
    public Bic? Bic => _state.Bic is { } value ? Bic.Create(value).Value : null;
    /// <summary>Gets the name of the bank.</summary>
    public string BankName => _state.BankName!;
    /// <summary>Gets the address of the bank.</summary>
    public PostalAddress BankAddress
    {
        get;
    }
    /// <summary>Gets the sensitive address of the account holder. Do not log.</summary>
    public PostalAddress RecipientAddress
    {
        get;
    }

    /// <summary>Exports the immutable snapshot that persistence stores. It holds recipient details: protect it and do not log it.</summary>
    public UsBankAccountState ExportState() => _state;

    /// <summary>Validates entered or persisted details and removes the spaces around names and addresses.</summary>
    /// <param name="state">The details.</param>
    /// <returns>The account, or an input-independent failure for every field to correct.</returns>
    public static Result<UsBankAccount> Restore(UsBankAccountState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var errors = new ValidationErrors();
        CheckIdentifiers(errors, state);
        var bankName = SanitizedText.Required(errors, state.BankName, "bankName", "Bank name", AdminDomainLimits.MaxNameLength);
        var bankAddress = CreateAddress(errors, state.BankAddress, "bank");
        var recipientAddress = CreateAddress(errors, state.RecipientAddress, "recipient");
        return errors.HasErrors || bankAddress is null || recipientAddress is null
            ? errors.ToResult<UsBankAccount>()
            : Result.Ok(new UsBankAccount(
                state with
                {
                    BankName = bankName,
                    BankAddress = Export(bankAddress),
                    RecipientAddress = Export(recipientAddress)
                },
                bankAddress,
                recipientAddress));
    }

    /// <inheritdoc />
    public override string ToString() => "UsBankAccount [redacted]";

    /// <inheritdoc />
    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return _state;
    }

    private static void CheckIdentifiers(ValidationErrors errors, UsBankAccountState state)
    {
        if (state.AccountNumber is not { Length: >= 1 and <= MaxAccountNumberLength }
            || !state.AccountNumber.All(static character => char.IsAsciiDigit(character) || character is >= 'A' and <= 'Z'))
        {
            errors.Add("accountNumber", "Enter up to 17 digits or capital letters, without spaces or hyphens.");
        }
        if (state.AccountType is not (UsAccountType.Checking or UsAccountType.Savings))
        {
            errors.Add("accountType", "Select checking or savings.");
        }
        if (state.AchRoutingNumber is null && state.WireRoutingNumber is null)
        {
            errors.Add("achRoutingNumber", "Enter the routing number for ACH transfers, for wire transfers, or both.");
        }
        if (state.AchRoutingNumber is { } ach && UsRoutingNumber.Create(ach).IsFailure)
        {
            errors.Add("achRoutingNumber", "Check the nine digits of the ACH routing number.");
        }
        if (state.WireRoutingNumber is { } wire && UsRoutingNumber.Create(wire).IsFailure)
        {
            errors.Add("wireRoutingNumber", "Check the nine digits of the wire routing number.");
        }
        if (state.Bic is { } bic && Bic.Create(bic).IsFailure)
        {
            errors.Add("bic", "Check the BIC: it has 8 or 11 capital letters and digits.");
        }
    }

    private static PostalAddress? CreateAddress(ValidationErrors errors, PaymentAddressState? state, string owner)
    {
        if (state is null)
        {
            errors.Add(owner + "Address", "The address is required.");
            return null;
        }

        var address = PostalAddress.Create(state.Street, complement: null, neighborhood: null, state.PostalCode, state.City, state.State, state.Country);
        if (address.IsFailure)
        {
            foreach (var (part, messages) in address.ErrorDetails.ValidationErrors!)
            {
                errors.Add($"{owner}{char.ToUpperInvariant(part[0])}{part[1..]}", messages[0]);
            }
            return null;
        }
        if (address.Value.Country == UnitedStates && address.Value.State is null)
        {
            errors.Add(owner + "State", "State is required for an address in the United States.");
        }
        return address.Value;
    }

    private static PaymentAddressState Export(PostalAddress address) =>
        new(address.Street, address.City, address.State, address.PostalCode, address.Country.Value);
}
