using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.PaymentAccounts;

/// <summary>Protects the format rules of payment recipient details for each recipient rail.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class PaymentRecipientRuleTests
{
    [Fact]
    public void An_iban_recipient_exposes_only_its_bank_identifiers_for_authorized_rendering()
    {
        // Arrange
        const string iban = "DE89370400440532013000";

        // Act
        var recipient = PaymentRecipientDetails.CreateIban("Recipient", iban, "COBADEFFXXX", Currency.Eur).Value;

        // Assert
        recipient.Kind.ShouldBe(PaymentAccountKind.Iban);
        recipient.SettlementCurrency.ShouldBe(Currency.Eur);
        recipient.RecipientName.ShouldBe("Recipient");
        recipient.BankIban.ShouldNotBeNull().Value.ShouldBe(iban);
        recipient.BankBic.ShouldNotBeNull().Value.ShouldBe("COBADEFFXXX");
        recipient.Pix.ShouldBeNull();
        recipient.BankIspb.ShouldBeNull();
        recipient.BankAccountNumber.ShouldBeNull();
        recipient.HolderTaxId.ShouldBeNull();
        recipient.MaskedIdentifier.ShouldBe("…3000");
    }

    [Fact]
    public void A_pix_recipient_exposes_only_its_typed_key_and_settles_in_real()
    {
        // Arrange
        const string key = "payments@example.com";

        // Act
        var recipient = PaymentRecipientDetails.CreatePix("Recipient", PixKeyType.Email, key).Value;

        // Assert
        recipient.Kind.ShouldBe(PaymentAccountKind.Pix);
        recipient.SettlementCurrency.ShouldBe(Currency.Brl);
        recipient.Pix.ShouldNotBeNull();
        recipient.BankIban.ShouldBeNull();
        recipient.BankBic.ShouldBeNull();
        recipient.BankAccountType.ShouldBe(BrazilianAccountType.None);
        recipient.MaskedIdentifier.ShouldBe("….com");
    }

    [Fact]
    public void A_brazilian_bank_recipient_exposes_its_bank_fields_and_fully_masks_a_short_account_number()
    {
        // Arrange
        const string taxId = "11122233396";

        // Act
        var recipient = PaymentRecipientDetails.CreateBrazilian("Recipient", "12345678", "0001", "1234", BrazilianAccountType.Savings, taxId).Value;

        // Assert
        recipient.Kind.ShouldBe(PaymentAccountKind.BrazilianBank);
        recipient.SettlementCurrency.ShouldBe(Currency.Brl);
        recipient.BankIspb.ShouldBe("12345678");
        recipient.BankBranch.ShouldBe("0001");
        recipient.BankAccountNumber.ShouldBe("1234");
        recipient.BankAccountType.ShouldBe(BrazilianAccountType.Savings);
        recipient.HolderTaxId.ShouldBe(taxId);
        recipient.BankIban.ShouldBeNull();
        recipient.Pix.ShouldBeNull();
        recipient.MaskedIdentifier.ShouldBe("****");
    }

    [Theory]
    [InlineData("علی\u200Cرضا")]
    [InlineData("क्\u200Dष")]
    public void A_recipient_name_may_hold_the_joiners_its_script_needs(string name)
    {
        // Arrange
        const string iban = "DE89370400440532013000";

        // Act
        var recipient = PaymentRecipientDetails.CreateIban(name, iban, "COBADEFFXXX", Currency.Eur);
        var account = PaymentAccount.Create(Guid.CreateVersion7(), name, recipient.Value, "staff-1", new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero));

        // Assert
        account.IsSuccess.ShouldBeTrue();
        account.Value.Label.ShouldBe(name);
    }

    [Theory]
    [InlineData("blank-name")]
    [InlineData("padded-name")]
    [InlineData("overlong-name")]
    [InlineData("control-character-name")]
    public void A_recipient_needs_a_clean_name_within_the_name_limit(string invalid)
    {
        // Arrange
        var name = invalid switch
        {
            "blank-name" => " ",
            "padded-name" => " Recipient ",
            "overlong-name" => new string('a', AdminDomainLimits.MaxNameLength + 1),
            _ => "Recipient\n"
        };

        // Act
        var result = PaymentRecipientDetails.CreateIban(name, "DE89370400440532013000", "COBADEFFXXX", Currency.Eur);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["recipientName"]);
    }

    [Theory]
    [InlineData("DE00370400440532013000", "COBADEFFXXX")]
    [InlineData("DE89370400440532013000", "not-a-bic")]
    [InlineData(null, "COBADEFFXXX")]
    [InlineData("DE89370400440532013000", null)]
    public void An_iban_recipient_needs_a_valid_iban_and_bic(string? iban, string? bic)
    {
        // Arrange
        const string name = "Recipient";

        // Act
        var result = PaymentRecipientDetails.CreateIban(name, iban, bic, Currency.Eur);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["recipient"]);
    }

    [Theory]
    [InlineData("ispb-too-short")]
    [InlineData("ispb-missing")]
    [InlineData("ispb-in-lower-case")]
    [InlineData("branch-too-long")]
    [InlineData("branch-empty")]
    [InlineData("branch-with-letters")]
    [InlineData("account-number-missing")]
    [InlineData("account-number-empty")]
    [InlineData("account-number-too-long")]
    [InlineData("account-number-with-punctuation")]
    [InlineData("no-account-type")]
    [InlineData("undefined-account-type")]
    [InlineData("taxpayer-identifier-missing")]
    public void A_brazilian_bank_recipient_needs_canonical_bank_fields_a_selected_account_type_and_a_valid_taxpayer_identifier(string invalid)
    {
        // Arrange
        var ispb = invalid switch
        {
            "ispb-too-short" => "1234567",
            "ispb-missing" => null,
            "ispb-in-lower-case" => "1234567a",
            _ => "12345678"
        };
        var branch = invalid switch
        {
            "branch-too-long" => "12345",
            "branch-empty" => "",
            "branch-with-letters" => "12A4",
            _ => "1234"
        };
        var accountNumber = invalid switch
        {
            "account-number-missing" => null,
            "account-number-empty" => "",
            "account-number-too-long" => new string('1', 21),
            "account-number-with-punctuation" => "12345-6",
            _ => "123456"
        };
        var accountType = invalid switch
        {
            "no-account-type" => BrazilianAccountType.None,
            "undefined-account-type" => (BrazilianAccountType)999,
            _ => BrazilianAccountType.Checking
        };
        var taxId = invalid == "taxpayer-identifier-missing" ? null : "11122233396";

        // Act
        var result = PaymentRecipientDetails.CreateBrazilian("Recipient", ispb, branch, accountNumber, accountType, taxId);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["recipient"]);
    }

    [Theory]
    [InlineData("missing-snapshot")]
    [InlineData("undefined-rail")]
    [InlineData("iban-with-a-pix-key")]
    [InlineData("iban-with-a-pix-type")]
    [InlineData("iban-with-a-branch")]
    [InlineData("iban-with-an-account-number")]
    [InlineData("iban-with-an-account-type")]
    [InlineData("iban-with-a-taxpayer-identifier")]
    public void A_stored_recipient_must_name_a_known_rail_and_carry_only_that_rails_fields(string corruption)
    {
        // Arrange
        var stored = PaymentRecipientDetails.CreateIban("Recipient", "DE89370400440532013000", "COBADEFFXXX", Currency.Eur).Value.ExportState();
        var corrupt = corruption switch
        {
            "missing-snapshot" => null,
            "undefined-rail" => stored with { Kind = (PaymentAccountKind)999 },
            "iban-with-a-pix-key" => stored with { PixKey = "payments@example.com" },
            "iban-with-a-pix-type" => stored with { PixType = PixKeyType.Email },
            "iban-with-a-branch" => stored with { Branch = "0001" },
            "iban-with-an-account-number" => stored with { AccountNumber = "123456" },
            "iban-with-an-account-type" => stored with { AccountType = BrazilianAccountType.Checking },
            "iban-with-a-taxpayer-identifier" => stored with { TaxId = "11122233396" },
            _ => throw new ArgumentOutOfRangeException(nameof(corruption))
        };

        // Act
        var restored = PaymentRecipientDetails.Restore(corrupt);

        // Assert
        restored.Status.ShouldBe(ResultStatus.Invalid);
        PaymentRecipientDetails.Restore(stored).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Recipients_compare_by_their_details()
    {
        // Arrange
        const string iban = "DE89370400440532013000";

        // Act
        var recipient = PaymentRecipientDetails.CreateIban("Recipient", iban, "COBADEFFXXX", Currency.Eur).Value;
        var same = PaymentRecipientDetails.CreateIban("Recipient", iban, "COBADEFFXXX", Currency.Eur).Value;
        var renamed = PaymentRecipientDetails.CreateIban("Another recipient", iban, "COBADEFFXXX", Currency.Eur).Value;

        // Assert
        recipient.ShouldBe(same);
        recipient.ShouldNotBe(renamed);
    }
}
