using System.ComponentModel.DataAnnotations;
using ViajantesTurismo.Admin.Contracts.Application;
using SharedKernel.BuildingBlocks;

namespace ViajantesTurismo.Management.Web.Components.Pages.Payments;

/// <summary>Editable form state for a payment account and its recipient details.</summary>
public sealed class PaymentAccountFormModel
{
    private const string UnitedStates = "US";

    /// <summary>Display label identifying the account.</summary>
    [Required, StringLength(128)] public string Label { get; set; } = string.Empty;
    /// <summary>Name of the account holder receiving payments.</summary>
    [Required, StringLength(128)] public string RecipientName { get; set; } = string.Empty;
    /// <summary>Account kind that decides which recipient fields apply.</summary>
    public PaymentAccountKindDto Kind { get; set; } = PaymentAccountKindDto.Iban;
    /// <summary>Currency the account settles in; only editable for IBAN accounts.</summary>
    public string SettlementCurrency { get; set; } = Currency.Eur.Code;
    /// <summary>IBAN, used when the kind is IBAN.</summary>
    public string Iban { get; set; } = string.Empty;
    /// <summary>BIC/SWIFT code, used when the kind is IBAN and, when the bank has one, for US bank accounts.</summary>
    public string Bic { get; set; } = string.Empty;
    /// <summary>Type of the Pix key, used when the kind is Pix.</summary>
    public PixKeyTypeDto PixKeyType { get; set; } = PixKeyTypeDto.Email;
    /// <summary>Pix key value, used when the kind is Pix.</summary>
    public string PixKey { get; set; } = string.Empty;
    /// <summary>ISPB bank identifier, used for Brazilian bank accounts.</summary>
    public string Ispb { get; set; } = string.Empty;
    /// <summary>Optional bank branch, used for Brazilian bank accounts.</summary>
    public string Branch { get; set; } = string.Empty;
    /// <summary>Bank account number, used for Brazilian and US bank accounts.</summary>
    public string AccountNumber { get; set; } = string.Empty;
    /// <summary>Checking or savings type, used for Brazilian bank accounts.</summary>
    public BrazilianAccountTypeDto AccountType { get; set; } = BrazilianAccountTypeDto.Checking;
    /// <summary>Recipient tax identifier, used for Brazilian bank accounts.</summary>
    public string TaxId { get; set; } = string.Empty;
    /// <summary>Checking or savings type, used for US bank accounts.</summary>
    public UsAccountTypeDto UsAccountType { get; set; } = UsAccountTypeDto.Checking;
    /// <summary>Routing number for ACH transfers, used for US bank accounts.</summary>
    public string AchRoutingNumber { get; set; } = string.Empty;
    /// <summary>Routing number for domestic wire transfers, used for US bank accounts.</summary>
    public string WireRoutingNumber { get; set; } = string.Empty;
    /// <summary>Name of the bank, used for US bank accounts.</summary>
    public string BankName { get; set; } = string.Empty;
    /// <summary>Street of the bank, used for US bank accounts.</summary>
    public string BankStreet { get; set; } = string.Empty;
    /// <summary>City of the bank, used for US bank accounts.</summary>
    public string BankCity { get; set; } = string.Empty;
    /// <summary>State of the bank, used for US bank accounts.</summary>
    public string BankState { get; set; } = string.Empty;
    /// <summary>Postal code of the bank, used for US bank accounts.</summary>
    public string BankPostalCode { get; set; } = string.Empty;
    /// <summary>Country code of the bank, used for US bank accounts.</summary>
    public string BankCountry { get; set; } = UnitedStates;
    /// <summary>Street of the account holder, used for US bank accounts.</summary>
    public string RecipientStreet { get; set; } = string.Empty;
    /// <summary>City of the account holder, used for US bank accounts.</summary>
    public string RecipientCity { get; set; } = string.Empty;
    /// <summary>State or region of the account holder, used for US bank accounts.</summary>
    public string RecipientState { get; set; } = string.Empty;
    /// <summary>Postal code of the account holder, used for US bank accounts.</summary>
    public string RecipientPostalCode { get; set; } = string.Empty;
    /// <summary>Country code of the account holder, used for US bank accounts.</summary>
    public string RecipientCountry { get; set; } = string.Empty;
    /// <summary>Builds the recipient DTO, keeping only the fields that apply to the selected kind.</summary>
    public PaymentRecipientDto Recipient() => new()
    {
        Kind = Kind,
        RecipientName = RecipientName,
        SettlementCurrency = Kind switch
        {
            PaymentAccountKindDto.Iban => SettlementCurrency,
            PaymentAccountKindDto.UsBank => Currency.Usd.Code,
            _ => Currency.Brl.Code
        },
        Iban = Kind == PaymentAccountKindDto.Iban ? Iban : null,
        Bic = Kind == PaymentAccountKindDto.Iban ? Bic : null,
        PixKey = Kind == PaymentAccountKindDto.Pix ? PixKey : null,
        PixKeyType = Kind == PaymentAccountKindDto.Pix ? PixKeyType : PixKeyTypeDto.None,
        Ispb = Kind == PaymentAccountKindDto.BrazilianBank ? Ispb : null,
        Branch = Kind == PaymentAccountKindDto.BrazilianBank && !string.IsNullOrWhiteSpace(Branch) ? Branch : null,
        AccountNumber = Kind == PaymentAccountKindDto.BrazilianBank ? AccountNumber : null,
        TaxId = Kind == PaymentAccountKindDto.BrazilianBank ? TaxId : null,
        AccountType = Kind == PaymentAccountKindDto.BrazilianBank ? AccountType : BrazilianAccountTypeDto.None,
        UsBankAccount = Kind == PaymentAccountKindDto.UsBank ? UsBankAccount() : null
    };
    /// <summary>Creates a form model from existing payment account details, mapping null values to empty strings.</summary>
    public static PaymentAccountFormModel From(GetPaymentAccountDetailsDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var model = FromRecipient(dto);
        if (dto.Recipient.UsBankAccount is { } usBank)
        {
            model.OpenUsBankAccount(usBank);
        }
        return model;
    }

    /// <inheritdoc />
    public override string ToString() => "PaymentAccountFormModel [redacted]";

    private static PaymentAccountFormModel FromRecipient(GetPaymentAccountDetailsDto dto) => new()
    {
        Label = dto.Account.Label,
        RecipientName = dto.Recipient.RecipientName,
        Kind = dto.Recipient.Kind,
        SettlementCurrency = dto.Recipient.SettlementCurrency,
        Iban = dto.Recipient.Iban ?? string.Empty,
        Bic = dto.Recipient.Bic ?? string.Empty,
        PixKeyType = dto.Recipient.PixKeyType,
        PixKey = dto.Recipient.PixKey ?? string.Empty,
        Ispb = dto.Recipient.Ispb ?? string.Empty,
        Branch = dto.Recipient.Branch ?? string.Empty,
        AccountNumber = dto.Recipient.AccountNumber ?? string.Empty,
        AccountType = dto.Recipient.AccountType,
        TaxId = dto.Recipient.TaxId ?? string.Empty
    };

    private UsBankAccountDto UsBankAccount() => new()
    {
        AccountNumber = AccountNumber,
        AccountType = UsAccountType,
        AchRoutingNumber = NullIfBlank(AchRoutingNumber),
        WireRoutingNumber = NullIfBlank(WireRoutingNumber),
        Bic = NullIfBlank(Bic),
        BankName = BankName,
        BankAddress = new PaymentAddressDto
        {
            Street = BankStreet,
            City = BankCity,
            State = NullIfBlank(BankState),
            PostalCode = BankPostalCode,
            Country = BankCountry
        },
        RecipientAddress = new PaymentAddressDto
        {
            Street = RecipientStreet,
            City = RecipientCity,
            State = NullIfBlank(RecipientState),
            PostalCode = RecipientPostalCode,
            Country = RecipientCountry
        }
    };

    private void OpenUsBankAccount(UsBankAccountDto account)
    {
        AccountNumber = account.AccountNumber;
        UsAccountType = account.AccountType;
        AchRoutingNumber = account.AchRoutingNumber ?? string.Empty;
        WireRoutingNumber = account.WireRoutingNumber ?? string.Empty;
        Bic = account.Bic ?? string.Empty;
        BankName = account.BankName;
        BankStreet = account.BankAddress.Street;
        BankCity = account.BankAddress.City;
        BankState = account.BankAddress.State ?? string.Empty;
        BankPostalCode = account.BankAddress.PostalCode;
        BankCountry = account.BankAddress.Country;
        RecipientStreet = account.RecipientAddress.Street;
        RecipientCity = account.RecipientAddress.City;
        RecipientState = account.RecipientAddress.State ?? string.Empty;
        RecipientPostalCode = account.RecipientAddress.PostalCode;
        RecipientCountry = account.RecipientAddress.Country;
    }

    private static string? NullIfBlank(string value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
