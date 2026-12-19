using TestTraits = ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.TestTraits;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(SharedKernel.Testing.TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.PaymentsCapability)]
public sealed class PaymentRecipientContractTests
{
    [Theory]
    [InlineData(PixKeyTypeDto.Cpf, "52998224725")]
    [InlineData(PixKeyTypeDto.Cnpj, "11222333000181")]
    [InlineData(PixKeyTypeDto.Phone, "+5511999999999")]
    [InlineData(PixKeyTypeDto.Email, "recipient@example.test")]
    [InlineData(PixKeyTypeDto.Evp, "00000000-0000-4000-8000-000000000001")]
    public void Typed_pix_keys_validate_without_disclosing_identifiers_in_summaries(PixKeyTypeDto type, string key)
    {
        // Arrange
        var input = new PaymentRecipientDto
        {
            Kind = PaymentAccountKindDto.Pix,
            SettlementCurrency = "BRL",
            RecipientName = "Checked recipient",
            PixKeyType = type,
            PixKey = key
        };

        // Act
        var recipient = PaymentAccountMappings.ToRecipient(input);

        // Assert
        recipient.IsSuccess.ShouldBeTrue();
        recipient.Value.MaskedIdentifier.ShouldNotBe(key);
        recipient.Value.ToString().ShouldNotContain(key, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(BrazilianAccountTypeDto.Checking, "0001", "52998224725")]
    [InlineData(BrazilianAccountTypeDto.Salary, "1", "52998224725")]
    [InlineData(BrazilianAccountTypeDto.Savings, "9999", "11222333000181")]
    [InlineData(BrazilianAccountTypeDto.Payment, null, "11222333000181")]
    public void Brazilian_bank_inputs_preserve_the_selected_account_type_and_taxpayer_format(BrazilianAccountTypeDto type, string? branch, string taxId)
    {
        // Arrange
        var input = new PaymentRecipientDto
        {
            Kind = PaymentAccountKindDto.BrazilianBank,
            SettlementCurrency = "BRL",
            RecipientName = "Checked recipient",
            AccountType = type,
            Ispb = "00000000",
            Branch = branch,
            AccountNumber = "123456",
            TaxId = taxId
        };

        // Act
        var recipient = PaymentAccountMappings.ToRecipient(input);

        // Assert
        recipient.IsSuccess.ShouldBeTrue();
        recipient.Value.HolderTaxId.ShouldBe(taxId);
        recipient.Value.MaskedIdentifier.ShouldNotContain("123456", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("currency")]
    [InlineData("kind")]
    [InlineData("pix-type")]
    [InlineData("account-type")]
    [InlineData("mixed-pix")]
    [InlineData("mixed-bank")]
    [InlineData("mixed-tax")]
    [InlineData("mixed-branch")]
    [InlineData("mixed-number")]
    [InlineData("mixed-account-type")]
    [InlineData("mixed-pix-type")]
    [InlineData("mixed-us-bank")]
    [InlineData("undefined-rail")]
    [InlineData("currency-malformed")]
    [InlineData("currency-unknown")]
    [InlineData("currency-empty")]
    public void Recipient_contracts_reject_undefined_labels_and_fields_from_another_rail(string field)
    {
        // Arrange
        var input = new PaymentRecipientDto
        {
            Kind = PaymentAccountKindDto.Iban,
            SettlementCurrency = "EUR",
            RecipientName = "Checked recipient",
            Iban = "DE89370400440532013000",
            Bic = "COBADEFFXXX"
        };
        input = field switch
        {
            "currency" => input with { SettlementCurrency = "JPY" },
            "currency-malformed" => input with { SettlementCurrency = "E1R" },
            "currency-unknown" => input with { SettlementCurrency = "ZZZ" },
            "currency-empty" => input with { SettlementCurrency = "" },
            "kind" => input with { Kind = (PaymentAccountKindDto)999 },
            "pix-type" => input with { PixKeyType = (PixKeyTypeDto)999 },
            "account-type" => input with { AccountType = (BrazilianAccountTypeDto)999 },
            "mixed-pix" => input with { PixKey = "recipient@example.test" },
            "mixed-bank" => input with { Ispb = "00000000" },
            "mixed-tax" => input with { TaxId = "52998224725" },
            "mixed-branch" => input with { Branch = "0001" },
            "mixed-number" => input with { AccountNumber = "123456" },
            "mixed-account-type" => input with { AccountType = BrazilianAccountTypeDto.Checking },
            "mixed-us-bank" => input with { UsBankAccount = PaymentApplicationInputs.UsBankAccount },
            "mixed-pix-type" => input with { PixKeyType = PixKeyTypeDto.Email },
            "undefined-rail" => input with { Kind = PaymentAccountKindDto.None },
            _ => throw new ArgumentOutOfRangeException(nameof(field))
        };

        // Act
        var recipient = PaymentAccountMappings.ToRecipient(input);

        // Assert
        recipient.IsFailure.ShouldBeTrue();
        recipient.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["recipient"]);
        recipient.ToString().ShouldNotContain("DE89370400440532013000", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("pix-in-euro")]
    [InlineData("pix-with-iban")]
    [InlineData("pix-with-bic")]
    [InlineData("pix-with-bank-field")]
    [InlineData("bank-in-euro")]
    [InlineData("bank-with-iban")]
    [InlineData("bank-with-bic")]
    [InlineData("bank-with-pix-key")]
    [InlineData("bank-with-pix-type")]
    public void Pix_and_bank_recipients_reject_settlement_currency_and_fields_from_another_rail(string field)
    {
        // Arrange
        var pix = new PaymentRecipientDto
        {
            Kind = PaymentAccountKindDto.Pix,
            SettlementCurrency = "BRL",
            RecipientName = "Checked recipient",
            PixKeyType = PixKeyTypeDto.Cpf,
            PixKey = "52998224725"
        };
        var bank = new PaymentRecipientDto
        {
            Kind = PaymentAccountKindDto.BrazilianBank,
            SettlementCurrency = "BRL",
            RecipientName = "Checked recipient",
            AccountType = BrazilianAccountTypeDto.Checking,
            Ispb = "00000000",
            Branch = "0001",
            AccountNumber = "123456",
            TaxId = "52998224725"
        };
        var input = field switch
        {
            "pix-in-euro" => pix with { SettlementCurrency = "EUR" },
            "pix-with-iban" => pix with { Iban = "DE89370400440532013000" },
            "pix-with-bic" => pix with { Bic = "COBADEFFXXX" },
            "pix-with-bank-field" => pix with { Branch = "0001" },
            "bank-in-euro" => bank with { SettlementCurrency = "EUR" },
            "bank-with-iban" => bank with { Iban = "DE89370400440532013000" },
            "bank-with-bic" => bank with { Bic = "COBADEFFXXX" },
            "bank-with-pix-key" => bank with { PixKey = "52998224725" },
            "bank-with-pix-type" => bank with { PixKeyType = PixKeyTypeDto.Cpf },
            _ => throw new ArgumentOutOfRangeException(nameof(field))
        };

        // Act
        var recipient = PaymentAccountMappings.ToRecipient(input);

        // Assert
        recipient.IsFailure.ShouldBeTrue();
        recipient.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["recipient"]);
    }

    [Theory]
    [InlineData(UsAccountTypeDto.Checking, UsAccountType.Checking)]
    [InlineData(UsAccountTypeDto.Savings, UsAccountType.Savings)]
    public void Us_bank_inputs_reach_the_domain_and_return_unchanged(UsAccountTypeDto type, UsAccountType expected)
    {
        // Arrange
        var usBank = PaymentApplicationInputs.UsBankAccount with
        {
            AccountType = type
        };
        var input = PaymentApplicationInputs.UsBankRecipient with
        {
            UsBankAccount = usBank
        };

        // Act
        var recipient = PaymentAccountMappings.ToRecipient(input);

        // Assert
        recipient.IsSuccess.ShouldBeTrue();
        var account = recipient.Value.UsBank.ShouldNotBeNull();
        account.AccountType.ShouldBe(expected);
        PaymentAccountMappings.ToDto(account.ExportState()).ShouldBe(usBank);
    }

    [Theory]
    [InlineData("in-euro")]
    [InlineData("without-an-account")]
    [InlineData("with-an-iban")]
    [InlineData("with-a-bic-of-another-rail")]
    [InlineData("with-a-pix-key")]
    [InlineData("with-a-pix-type")]
    [InlineData("with-a-brazilian-bank-field")]
    [InlineData("undefined-account-type")]
    public void Us_bank_recipients_reject_another_currency_and_fields_from_another_rail(string field)
    {
        // Arrange
        var bank = PaymentApplicationInputs.UsBankRecipient;
        var input = field switch
        {
            "in-euro" => bank with { SettlementCurrency = "EUR" },
            "without-an-account" => bank with { UsBankAccount = null },
            "with-an-iban" => bank with { Iban = "DE89370400440532013000" },
            "with-a-bic-of-another-rail" => bank with { Bic = "COBADEFFXXX" },
            "with-a-pix-key" => bank with { PixKey = "52998224725" },
            "with-a-pix-type" => bank with { PixKeyType = PixKeyTypeDto.Cpf },
            "with-a-brazilian-bank-field" => bank with { AccountNumber = "123456" },
            "undefined-account-type" => bank with { UsBankAccount = PaymentApplicationInputs.UsBankAccount with { AccountType = (UsAccountTypeDto)999 } },
            _ => throw new ArgumentOutOfRangeException(nameof(field))
        };

        // Act
        var recipient = PaymentAccountMappings.ToRecipient(input);

        // Assert
        recipient.IsFailure.ShouldBeTrue();
        recipient.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["recipient"]);
    }

    [Fact]
    public void A_us_bank_account_without_addresses_is_invalid_instead_of_failing_the_request()
    {
        // Arrange
        var input = PaymentApplicationInputs.UsBankRecipient with
        {
            UsBankAccount = PaymentApplicationInputs.UsBankAccount with
            {
                BankAddress = null!,
                RecipientAddress = null!
            }
        };

        // Act
        var recipient = PaymentAccountMappings.ToRecipient(input);

        // Assert
        recipient.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["bankAddress", "recipientAddress"]);
    }

    [Fact]
    public void A_mistyped_routing_number_is_reported_under_its_own_field()
    {
        // Arrange
        var input = PaymentApplicationInputs.UsBankRecipient with
        {
            UsBankAccount = PaymentApplicationInputs.UsBankAccount with
            {
                WireRoutingNumber = "026009539"
            }
        };

        // Act
        var recipient = PaymentAccountMappings.ToRecipient(input);

        // Assert
        recipient.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["wireRoutingNumber"]);
    }

    [Fact]
    public void Recipient_and_summary_mapping_reject_missing_inputs()
    {
        // Arrange
        Action recipient = () => PaymentAccountMappings.ToRecipient(null!);
        Action summary = () => PaymentAccountMappings.ToSummary(null!);

        // Act
        // Assert
        recipient.ShouldThrow<ArgumentNullException>().ParamName.ShouldBe("dto");
        summary.ShouldThrow<ArgumentNullException>().ParamName.ShouldBe("account");
    }

    [Fact]
    public void Missing_or_invalid_allocations_and_installments_fail_instead_of_approving_partial_inputs()
    {
        // Act
        var missingAllocations = FinancialMappings.Allocations(null);
        var missingInstallments = FinancialMappings.Installments(null);
        var nullAllocation = FinancialMappings.Allocations([null!]);
        var nullInstallment = FinancialMappings.Installments([null!]);
        var invalidAllocation = FinancialMappings.Allocations([new InstallmentAllocationDto { TargetId = Guid.Empty, Amount = 10m }]);
        var invalidInstallment = FinancialMappings.Installments([new PaymentInstallmentDto { Amount = -1m, DueDate = new DateOnly(2030, 1, 5) }]);

        // Assert
        missingAllocations.IsFailure.ShouldBeTrue();
        missingInstallments.IsFailure.ShouldBeTrue();
        nullAllocation.IsFailure.ShouldBeTrue();
        nullInstallment.IsFailure.ShouldBeTrue();
        invalidAllocation.IsFailure.ShouldBeTrue();
        invalidInstallment.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Currency_codes_are_normalized_to_upper_case_before_validation()
    {
        // Arrange
        var input = new PaymentRecipientDto
        {
            Kind = PaymentAccountKindDto.Iban,
            SettlementCurrency = " eur ",
            RecipientName = "Checked recipient",
            Iban = "DE89370400440532013000",
            Bic = "COBADEFFXXX"
        };

        // Act
        var recipient = PaymentAccountMappings.ToRecipient(input);

        // Assert
        recipient.IsSuccess.ShouldBeTrue();
        recipient.Value.SettlementCurrency.Code.ShouldBe("EUR");
    }
}
