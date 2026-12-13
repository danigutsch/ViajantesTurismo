using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.PaymentAccounts;

/// <summary>Protects what a payer needs to send US dollars to a US bank account.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class UsBankAccountRuleTests
{
    [Fact]
    public void A_us_bank_recipient_settles_in_dollars_and_exposes_only_its_us_bank_details()
    {
        // Act
        var recipient = PaymentRecipientDetails.CreateUsBank("Recipient", UsBankAccountData.Account).Value;

        // Assert
        recipient.Kind.ShouldBe(PaymentAccountKind.UsBank);
        recipient.SettlementCurrency.ShouldBe(Currency.Usd);
        recipient.MaskedIdentifier.ShouldBe("…6789");
        recipient.BankIban.ShouldBeNull();
        recipient.BankBic.ShouldBeNull();
        recipient.Pix.ShouldBeNull();
        recipient.BankAccountNumber.ShouldBeNull();
        var account = recipient.UsBank.ShouldNotBeNull();
        account.AccountNumber.ShouldBe("000123456789");
        account.AccountType.ShouldBe(UsAccountType.Checking);
        account.AchRoutingNumber.ShouldNotBeNull().Value.ShouldBe("021000021");
        account.WireRoutingNumber.ShouldNotBeNull().Value.ShouldBe("026009593");
        account.Bic.ShouldNotBeNull().Value.ShouldBe("CHASUS33");
        account.BankName.ShouldBe("Example Bank");
        account.BankAddress.State.ShouldBe("NY");
        account.RecipientAddress.Country.Value.ShouldBe("PT");
        account.ToString().ShouldBe("UsBankAccount [redacted]");
        account.ExportState().ToString().ShouldBe("UsBankAccountState [redacted]");
        account.ExportState().BankAddress.ShouldNotBeNull().ToString().ShouldBe("PaymentAddressState [redacted]");
    }

    [Theory]
    [InlineData("021000021", null)]
    [InlineData(null, "026009593")]
    public void One_routing_number_is_enough_because_some_accounts_receive_only_ach_or_only_wires(string? ach, string? wire)
    {
        // Arrange
        var account = UsBankAccountData.Account with
        {
            AchRoutingNumber = ach,
            WireRoutingNumber = wire,
            Bic = null
        };

        // Act
        var recipient = PaymentRecipientDetails.CreateUsBank("Recipient", account).Value.UsBank.ShouldNotBeNull();

        // Assert
        string?[] routingNumbers = [recipient.AchRoutingNumber?.Value, recipient.WireRoutingNumber?.Value];
        routingNumbers.ShouldBe([ach, wire]);
        recipient.Bic.ShouldBeNull();
    }

    [Theory]
    [InlineData("account-number-missing", "accountNumber")]
    [InlineData("account-number-empty", "accountNumber")]
    [InlineData("account-number-too-long", "accountNumber")]
    [InlineData("account-number-with-punctuation", "accountNumber")]
    [InlineData("no-account-type", "accountType")]
    [InlineData("undefined-account-type", "accountType")]
    [InlineData("mistyped-ach", "achRoutingNumber")]
    [InlineData("mistyped-wire", "wireRoutingNumber")]
    [InlineData("no-routing-number", "achRoutingNumber")]
    [InlineData("invalid-bic", "bic")]
    [InlineData("bank-name-blank", "bankName")]
    [InlineData("bank-name-too-long", "bankName")]
    [InlineData("bank-address-missing", "bankAddress")]
    [InlineData("bank-city-blank", "bankCity")]
    [InlineData("bank-state-missing", "bankState")]
    [InlineData("recipient-address-missing", "recipientAddress")]
    [InlineData("recipient-street-blank", "recipientStreet")]
    [InlineData("recipient-postal-code-blank", "recipientPostalCode")]
    [InlineData("recipient-country-unknown", "recipientCountry")]
    public void An_incomplete_or_invalid_us_bank_account_names_the_field_to_correct(string invalid, string field)
    {
        // Arrange
        var valid = UsBankAccountData.Account;
        var account = invalid switch
        {
            "account-number-missing" => valid with { AccountNumber = null },
            "account-number-empty" => valid with { AccountNumber = "" },
            "account-number-too-long" => valid with { AccountNumber = new string('1', 18) },
            "account-number-with-punctuation" => valid with { AccountNumber = "1234-5678" },
            "no-account-type" => valid with { AccountType = UsAccountType.None },
            "undefined-account-type" => valid with { AccountType = (UsAccountType)999 },
            "mistyped-ach" => valid with { AchRoutingNumber = "021000012" },
            "mistyped-wire" => valid with { WireRoutingNumber = "026009539" },
            "no-routing-number" => valid with { AchRoutingNumber = null, WireRoutingNumber = null },
            "invalid-bic" => valid with { Bic = "CHASUS3" },
            "bank-name-blank" => valid with { BankName = " " },
            "bank-name-too-long" => valid with { BankName = new string('a', AdminDomainLimits.MaxNameLength + 1) },
            "bank-address-missing" => valid with { BankAddress = null },
            "bank-city-blank" => valid with { BankAddress = UsBankAccountData.BankAddress with { City = " " } },
            "bank-state-missing" => valid with { BankAddress = UsBankAccountData.BankAddress with { State = null } },
            "recipient-address-missing" => valid with { RecipientAddress = null },
            "recipient-street-blank" => valid with { RecipientAddress = UsBankAccountData.RecipientAddress with { Street = "" } },
            "recipient-postal-code-blank" => valid with { RecipientAddress = UsBankAccountData.RecipientAddress with { PostalCode = "" } },
            "recipient-country-unknown" => valid with { RecipientAddress = UsBankAccountData.RecipientAddress with { Country = "ZZ" } },
            _ => throw new ArgumentOutOfRangeException(nameof(invalid))
        };

        // Act
        var result = PaymentRecipientDetails.CreateUsBank("Recipient", account);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([field]);
    }

    [Fact]
    public void Every_wrong_field_is_reported_at_once_without_repeating_what_was_entered()
    {
        // Arrange
        var account = UsBankAccountData.Account with
        {
            AccountNumber = "secret number",
            WireRoutingNumber = "secret wire",
            RecipientAddress = UsBankAccountData.RecipientAddress with
            {
                Country = "secret country"
            }
        };

        // Act
        var result = PaymentRecipientDetails.CreateUsBank("Recipient", account);

        // Assert
        var errors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        errors.Keys.Order(StringComparer.Ordinal).ToArray().ShouldBe(["accountNumber", "recipientCountry", "wireRoutingNumber"]);
        errors.Values.SelectMany(messages => messages).ShouldNotContain(message => message.Contains("secret", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("missing-account")]
    [InlineData("settled-in-euro")]
    [InlineData("with-an-iban")]
    [InlineData("with-a-bic-of-another-rail")]
    [InlineData("with-a-pix-key")]
    [InlineData("with-a-brazilian-branch")]
    [InlineData("iban-with-a-us-account")]
    [InlineData("pix-with-a-us-account")]
    [InlineData("brazilian-bank-with-a-us-account")]
    public void A_stored_recipient_never_mixes_a_us_account_with_another_rail_or_currency(string corruption)
    {
        // Arrange
        var stored = PaymentRecipientDetails.CreateUsBank("Recipient", UsBankAccountData.Account).Value.ExportState();
        var corrupt = corruption switch
        {
            "missing-account" => stored with { UsBank = null },
            "settled-in-euro" => stored with { SettlementCurrency = Currency.Eur },
            "with-an-iban" => stored with { Iban = "DE89370400440532013000" },
            "with-a-bic-of-another-rail" => stored with { Bic = "COBADEFFXXX" },
            "with-a-pix-key" => stored with { PixKey = "payments@example.com" },
            "with-a-brazilian-branch" => stored with { Branch = "0001" },
            "iban-with-a-us-account" => PaymentRecipientDetails.CreateIban("Recipient", "DE89370400440532013000", "COBADEFFXXX", Currency.Usd).Value.ExportState() with { UsBank = UsBankAccountData.Account },
            "pix-with-a-us-account" => PaymentRecipientDetails.CreatePix("Recipient", PixKeyType.Email, "payments@example.com").Value.ExportState() with { UsBank = UsBankAccountData.Account },
            "brazilian-bank-with-a-us-account" => PaymentRecipientDetails.CreateBrazilian("Recipient", "12345678", "0001", "1234", BrazilianAccountType.Savings, "11122233396").Value.ExportState() with { UsBank = UsBankAccountData.Account },
            _ => throw new ArgumentOutOfRangeException(nameof(corruption))
        };

        // Act
        var restored = PaymentRecipientDetails.Restore(corrupt);

        // Assert
        restored.Status.ShouldBe(ResultStatus.Invalid);
        PaymentRecipientDetails.Restore(stored).Value.ShouldBe(PaymentRecipientDetails.CreateUsBank("Recipient", UsBankAccountData.Account).Value);
    }

    [Fact]
    public void Surrounding_spaces_in_names_and_addresses_are_removed_before_the_details_are_stored()
    {
        // Arrange
        var account = UsBankAccountData.Account with
        {
            BankName = " Example Bank ",
            BankAddress = UsBankAccountData.BankAddress with
            {
                Street = " 270 Park Avenue "
            }
        };

        // Act
        var recipient = PaymentRecipientDetails.CreateUsBank("Recipient", account).Value;

        // Assert
        recipient.ExportState().UsBank.ShouldBe(UsBankAccountData.Account);
    }
}
