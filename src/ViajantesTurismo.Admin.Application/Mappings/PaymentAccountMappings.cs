using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using SharedKernel.BuildingBlocks;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Mappings;

/// <summary>Maps validated payment recipients and masked, contract-owned staff projections.</summary>
public static class PaymentAccountMappings
{
    /// <summary>Maps the selected PaymentAccountKind without accepting undefined labels.</summary>
    public static PaymentAccountKindDto Map(PaymentAccountKind value) => value switch
    {
        PaymentAccountKind.None => PaymentAccountKindDto.None,
        PaymentAccountKind.Iban => PaymentAccountKindDto.Iban,
        PaymentAccountKind.BrazilianBank => PaymentAccountKindDto.BrazilianBank,
        PaymentAccountKind.Pix => PaymentAccountKindDto.Pix,
        PaymentAccountKind.UsBank => PaymentAccountKindDto.UsBank,
        _ => throw new ArgumentOutOfRangeException(nameof(value), "Unknown payment account label.")
    };

    /// <summary>Maps the selected PaymentAccountKind without accepting undefined labels.</summary>
    public static PaymentAccountKind Map(PaymentAccountKindDto value) => value switch
    {
        PaymentAccountKindDto.None => PaymentAccountKind.None,
        PaymentAccountKindDto.Iban => PaymentAccountKind.Iban,
        PaymentAccountKindDto.BrazilianBank => PaymentAccountKind.BrazilianBank,
        PaymentAccountKindDto.Pix => PaymentAccountKind.Pix,
        PaymentAccountKindDto.UsBank => PaymentAccountKind.UsBank,
        _ => throw new ArgumentOutOfRangeException(nameof(value), "Unknown payment account label.")
    };

    /// <summary>Maps the selected PaymentAccountStatus without accepting undefined labels.</summary>
    public static PaymentAccountStatusDto Map(PaymentAccountStatus value) => value switch
    {
        PaymentAccountStatus.Draft => PaymentAccountStatusDto.Draft,
        PaymentAccountStatus.Verified => PaymentAccountStatusDto.Verified,
        PaymentAccountStatus.Inactive => PaymentAccountStatusDto.Inactive,
        _ => throw new ArgumentOutOfRangeException(nameof(value), "Unknown payment account label.")
    };

    /// <summary>Maps the selected PaymentAccountStatus without accepting undefined labels.</summary>
    public static PaymentAccountStatus Map(PaymentAccountStatusDto value) => value switch
    {
        PaymentAccountStatusDto.Draft => PaymentAccountStatus.Draft,
        PaymentAccountStatusDto.Verified => PaymentAccountStatus.Verified,
        PaymentAccountStatusDto.Inactive => PaymentAccountStatus.Inactive,
        _ => throw new ArgumentOutOfRangeException(nameof(value), "Unknown payment account label.")
    };

    /// <summary>Maps the selected BrazilianAccountType without accepting undefined labels.</summary>
    public static BrazilianAccountTypeDto Map(BrazilianAccountType value) => value switch
    {
        BrazilianAccountType.None => BrazilianAccountTypeDto.None,
        BrazilianAccountType.Checking => BrazilianAccountTypeDto.Checking,
        BrazilianAccountType.Salary => BrazilianAccountTypeDto.Salary,
        BrazilianAccountType.Savings => BrazilianAccountTypeDto.Savings,
        BrazilianAccountType.Payment => BrazilianAccountTypeDto.Payment,
        _ => throw new ArgumentOutOfRangeException(nameof(value), "Unknown payment account label.")
    };

    /// <summary>Maps the selected BrazilianAccountType without accepting undefined labels.</summary>
    public static BrazilianAccountType Map(BrazilianAccountTypeDto value) => value switch
    {
        BrazilianAccountTypeDto.None => BrazilianAccountType.None,
        BrazilianAccountTypeDto.Checking => BrazilianAccountType.Checking,
        BrazilianAccountTypeDto.Salary => BrazilianAccountType.Salary,
        BrazilianAccountTypeDto.Savings => BrazilianAccountType.Savings,
        BrazilianAccountTypeDto.Payment => BrazilianAccountType.Payment,
        _ => throw new ArgumentOutOfRangeException(nameof(value), "Unknown payment account label.")
    };

    /// <summary>Maps the selected UsAccountType without accepting undefined labels.</summary>
    public static UsAccountTypeDto Map(UsAccountType value) => value switch
    {
        UsAccountType.None => UsAccountTypeDto.None,
        UsAccountType.Checking => UsAccountTypeDto.Checking,
        UsAccountType.Savings => UsAccountTypeDto.Savings,
        _ => throw new ArgumentOutOfRangeException(nameof(value), "Unknown payment account label.")
    };

    /// <summary>Maps the selected UsAccountType without accepting undefined labels.</summary>
    public static UsAccountType Map(UsAccountTypeDto value) => value switch
    {
        UsAccountTypeDto.None => UsAccountType.None,
        UsAccountTypeDto.Checking => UsAccountType.Checking,
        UsAccountTypeDto.Savings => UsAccountType.Savings,
        _ => throw new ArgumentOutOfRangeException(nameof(value), "Unknown payment account label.")
    };

    /// <summary>Maps the selected PaymentAccountVerificationMethod without accepting undefined labels.</summary>
    public static PaymentAccountVerificationMethodDto Map(PaymentAccountVerificationMethod value) => value switch
    {
        PaymentAccountVerificationMethod.None => PaymentAccountVerificationMethodDto.None,
        PaymentAccountVerificationMethod.BankStatement => PaymentAccountVerificationMethodDto.BankStatement,
        PaymentAccountVerificationMethod.BankConfirmation => PaymentAccountVerificationMethodDto.BankConfirmation,
        PaymentAccountVerificationMethod.RecipientConfirmation => PaymentAccountVerificationMethodDto.RecipientConfirmation,
        _ => throw new ArgumentOutOfRangeException(nameof(value), "Unknown payment account label.")
    };

    /// <summary>Maps the selected PaymentAccountVerificationMethod without accepting undefined labels.</summary>
    public static PaymentAccountVerificationMethod Map(PaymentAccountVerificationMethodDto value) => value switch
    {
        PaymentAccountVerificationMethodDto.None => PaymentAccountVerificationMethod.None,
        PaymentAccountVerificationMethodDto.BankStatement => PaymentAccountVerificationMethod.BankStatement,
        PaymentAccountVerificationMethodDto.BankConfirmation => PaymentAccountVerificationMethod.BankConfirmation,
        PaymentAccountVerificationMethodDto.RecipientConfirmation => PaymentAccountVerificationMethod.RecipientConfirmation,
        _ => throw new ArgumentOutOfRangeException(nameof(value), "Unknown payment account label.")
    };

    /// <summary>Maps the selected PaymentAccountReviewOutcome without accepting undefined labels.</summary>
    public static PaymentAccountReviewOutcomeDto Map(PaymentAccountReviewOutcome value) => value switch
    {
        PaymentAccountReviewOutcome.None => PaymentAccountReviewOutcomeDto.None,
        PaymentAccountReviewOutcome.Approved => PaymentAccountReviewOutcomeDto.Approved,
        PaymentAccountReviewOutcome.ChangesRequested => PaymentAccountReviewOutcomeDto.ChangesRequested,
        _ => throw new ArgumentOutOfRangeException(nameof(value), "Unknown payment account label.")
    };

    /// <summary>Maps the selected PaymentAccountReviewOutcome without accepting undefined labels.</summary>
    public static PaymentAccountReviewOutcome Map(PaymentAccountReviewOutcomeDto value) => value switch
    {
        PaymentAccountReviewOutcomeDto.None => PaymentAccountReviewOutcome.None,
        PaymentAccountReviewOutcomeDto.Approved => PaymentAccountReviewOutcome.Approved,
        PaymentAccountReviewOutcomeDto.ChangesRequested => PaymentAccountReviewOutcome.ChangesRequested,
        _ => throw new ArgumentOutOfRangeException(nameof(value), "Unknown payment account label.")
    };

    /// <summary>Maps the selected PaymentAccountReason without accepting undefined labels.</summary>
    public static PaymentAccountReasonDto Map(PaymentAccountReason value) => value switch
    {
        PaymentAccountReason.None => PaymentAccountReasonDto.None,
        PaymentAccountReason.DraftCreated => PaymentAccountReasonDto.DraftCreated,
        PaymentAccountReason.RecipientChanged => PaymentAccountReasonDto.RecipientChanged,
        PaymentAccountReason.BankCheckConfirmed => PaymentAccountReasonDto.BankCheckConfirmed,
        PaymentAccountReason.ReviewAccepted => PaymentAccountReasonDto.ReviewAccepted,
        PaymentAccountReason.ReviewChangesRequested => PaymentAccountReasonDto.ReviewChangesRequested,
        PaymentAccountReason.ApprovalWithdrawn => PaymentAccountReasonDto.ApprovalWithdrawn,
        PaymentAccountReason.NoLongerUsed => PaymentAccountReasonDto.NoLongerUsed,
        PaymentAccountReason.AccountReplaced => PaymentAccountReasonDto.AccountReplaced,
        PaymentAccountReason.SensitiveAccess => PaymentAccountReasonDto.SensitiveAccess,
        _ => throw new ArgumentOutOfRangeException(nameof(value), "Unknown payment account label.")
    };

    /// <summary>Maps the selected PaymentAccountReason without accepting undefined labels.</summary>
    public static PaymentAccountReason Map(PaymentAccountReasonDto value) => value switch
    {
        PaymentAccountReasonDto.None => PaymentAccountReason.None,
        PaymentAccountReasonDto.DraftCreated => PaymentAccountReason.DraftCreated,
        PaymentAccountReasonDto.RecipientChanged => PaymentAccountReason.RecipientChanged,
        PaymentAccountReasonDto.BankCheckConfirmed => PaymentAccountReason.BankCheckConfirmed,
        PaymentAccountReasonDto.ReviewAccepted => PaymentAccountReason.ReviewAccepted,
        PaymentAccountReasonDto.ReviewChangesRequested => PaymentAccountReason.ReviewChangesRequested,
        PaymentAccountReasonDto.ApprovalWithdrawn => PaymentAccountReason.ApprovalWithdrawn,
        PaymentAccountReasonDto.NoLongerUsed => PaymentAccountReason.NoLongerUsed,
        PaymentAccountReasonDto.AccountReplaced => PaymentAccountReason.AccountReplaced,
        PaymentAccountReasonDto.SensitiveAccess => PaymentAccountReason.SensitiveAccess,
        _ => throw new ArgumentOutOfRangeException(nameof(value), "Unknown payment account label.")
    };

    /// <summary>Hands every submitted field to the domain, which validates the selected rail and rejects fields of another one.</summary>
    public static Result<PaymentRecipientDetails> ToRecipient(PaymentRecipientDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var currency = Currency.Create(dto.SettlementCurrency);
        if (currency.IsFailure || !FinancialCurrencies.IsSupported(currency.Value) || !HasDefinedLabels(dto))
        {
            return PaymentAccountErrors.Invalid("recipient").ConvertError<PaymentRecipientDetails>();
        }

        return PaymentRecipientDetails.Restore(new PaymentRecipientState(
            Map(dto.Kind), dto.RecipientName, dto.Iban, dto.Bic, Map(dto.PixKeyType), dto.PixKey, dto.Ispb, dto.Branch, dto.AccountNumber,
            Map(dto.AccountType), dto.TaxId, dto.UsBankAccount is { } usBank ? ToState(usBank) : null, currency.Value));
    }

    /// <summary>Maps stored US bank account details for an explicitly authorized reader.</summary>
    public static UsBankAccountDto ToDto(UsBankAccountState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return new UsBankAccountDto
        {
            AccountNumber = state.AccountNumber!,
            AccountType = Map(state.AccountType),
            AchRoutingNumber = state.AchRoutingNumber,
            WireRoutingNumber = state.WireRoutingNumber,
            Bic = state.Bic,
            BankName = state.BankName!,
            BankAddress = ToDto(state.BankAddress!),
            RecipientAddress = ToDto(state.RecipientAddress!)
        };
    }

    /// <summary>Creates an ordinary masked projection without recipient names or identifiers.</summary>
    public static GetPaymentAccountDto ToSummary(PaymentAccount account)
    {
        ArgumentNullException.ThrowIfNull(account);
        return new GetPaymentAccountDto
        {
            SettlementCurrency = account.Current.Recipient.SettlementCurrency.Code,
            Id = account.Id,
            Version = account.Version,
            Label = account.Label,
            Kind = Map(account.Current.Recipient.Kind),
            Status = Map(account.Status),
            RevisionId = account.Current.Id,
            Revision = account.Current.Number,
            MaskedIdentifier = account.Current.Recipient.MaskedIdentifier,
            CreatedBy = account.Current.CreatedBy,
            CreatedAt = account.Current.CreatedAt,
            VerifiedBy = account.Current.VerifiedBy,
            VerifiedAt = account.Current.VerifiedAt,
            VerificationMethod = Map(account.Current.VerificationMethod),
            CheckedAt = account.Current.CheckedAt,
            SelfApproved = account.Current.IsSelfApproved,
            ActiveStaffCount = account.Current.VerifiedActiveStaffCount,
            ReviewedBy = account.ReviewedBy,
            ReviewedAt = account.ReviewedAt,
            ReviewOutcome = Map(account.ReviewOutcome),
            RequiresAttention = account.RequiresAttention
        };
    }

    private static bool HasDefinedLabels(PaymentRecipientDto dto) =>
        Enum.IsDefined(dto.Kind) && Enum.IsDefined(dto.PixKeyType) && Enum.IsDefined(dto.AccountType)
        && (dto.UsBankAccount is null || Enum.IsDefined(dto.UsBankAccount.AccountType));

    private static PaymentAddressDto ToDto(PaymentAddressState state) => new()
    {
        Street = state.Street!,
        City = state.City!,
        State = state.State,
        PostalCode = state.PostalCode!,
        Country = state.Country!
    };

    private static UsBankAccountState ToState(UsBankAccountDto dto) => new(
        dto.AccountNumber, Map(dto.AccountType), dto.AchRoutingNumber, dto.WireRoutingNumber, dto.Bic, dto.BankName, ToState(dto.BankAddress), ToState(dto.RecipientAddress));

    /// <summary>Keeps a missing address missing, because a JSON request can carry null here and the domain reports it as a field to correct.</summary>
    private static PaymentAddressState? ToState(PaymentAddressDto? dto) =>
        dto is null ? null : new PaymentAddressState(dto.Street, dto.City, dto.State, dto.PostalCode, dto.Country);

    private static PixKeyType Map(PixKeyTypeDto value) => value switch
    {
        PixKeyTypeDto.None => PixKeyType.None,
        PixKeyTypeDto.Cpf => PixKeyType.Cpf,
        PixKeyTypeDto.Cnpj => PixKeyType.Cnpj,
        PixKeyTypeDto.Phone => PixKeyType.Phone,
        PixKeyTypeDto.Email => PixKeyType.Email,
        PixKeyTypeDto.Evp => PixKeyType.Evp,
        _ => throw new ArgumentOutOfRangeException(nameof(value), "Unknown Pix key type.")
    };
}
