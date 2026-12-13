using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Payments;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Payments;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Unit)]
public sealed class PaymentAccountFormModelTests
{
    [Theory]
    [InlineData("0001", "0001")]
    [InlineData(" ", null)]
    public void A_bank_recipient_in_brazil_carries_only_bank_details_and_settles_in_reais(string branch, string? expectedBranch)
    {
        // Arrange
        var model = new PaymentAccountFormModel
        {
            RecipientName = "Ana Silva",
            Kind = PaymentAccountKindDto.BrazilianBank,
            SettlementCurrency = "EUR",
            Iban = "DE89370400440532013000",
            Bic = "COBADEFFXXX",
            PixKey = "ana@example.test",
            Ispb = "12345678",
            Branch = branch,
            AccountNumber = "123456",
            AccountType = BrazilianAccountTypeDto.Savings,
            TaxId = "12345678900"
        };

        // Act
        var recipient = model.Recipient();

        // Assert
        recipient.SettlementCurrency.ShouldBe("BRL");
        recipient.Iban.ShouldBeNull();
        recipient.Bic.ShouldBeNull();
        recipient.PixKey.ShouldBeNull();
        recipient.PixKeyType.ShouldBe(PixKeyTypeDto.None);
        recipient.Ispb.ShouldBe("12345678");
        recipient.Branch.ShouldBe(expectedBranch);
        recipient.AccountNumber.ShouldBe("123456");
        recipient.AccountType.ShouldBe(BrazilianAccountTypeDto.Savings);
        recipient.TaxId.ShouldBe("12345678900");
    }

    [Fact]
    public void A_pix_recipient_carries_only_the_pix_key()
    {
        // Arrange
        var model = new PaymentAccountFormModel
        {
            RecipientName = "Ana Silva",
            Kind = PaymentAccountKindDto.Pix,
            Iban = "DE89370400440532013000",
            PixKeyType = PixKeyTypeDto.Email,
            PixKey = "ana@example.test",
            Ispb = "12345678",
            TaxId = "12345678900"
        };

        // Act
        var recipient = model.Recipient();

        // Assert
        recipient.SettlementCurrency.ShouldBe("BRL");
        recipient.PixKey.ShouldBe("ana@example.test");
        recipient.PixKeyType.ShouldBe(PixKeyTypeDto.Email);
        recipient.Iban.ShouldBeNull();
        recipient.Ispb.ShouldBeNull();
        recipient.TaxId.ShouldBeNull();
        recipient.AccountType.ShouldBe(BrazilianAccountTypeDto.None);
    }

    [Fact]
    public void A_us_bank_recipient_settles_in_dollars_and_sends_blank_optional_numbers_as_missing()
    {
        // Arrange
        var model = new PaymentAccountFormModel
        {
            RecipientName = "Ana Silva",
            Kind = PaymentAccountKindDto.UsBank,
            SettlementCurrency = "EUR",
            Iban = "DE89370400440532013000",
            Ispb = "12345678",
            AccountNumber = "000123456789",
            UsAccountType = UsAccountTypeDto.Savings,
            AchRoutingNumber = "021000021",
            WireRoutingNumber = " ",
            Bic = "",
            BankName = "Example Bank",
            BankStreet = "270 Park Avenue",
            BankCity = "New York",
            BankState = "NY",
            BankPostalCode = "10017",
            RecipientStreet = "Rua Augusta 100",
            RecipientCity = "Lisboa",
            RecipientState = " ",
            RecipientPostalCode = "1100-053",
            RecipientCountry = "PT"
        };

        // Act
        var recipient = model.Recipient();

        // Assert
        recipient.SettlementCurrency.ShouldBe("USD");
        recipient.Iban.ShouldBeNull();
        recipient.Bic.ShouldBeNull();
        recipient.Ispb.ShouldBeNull();
        recipient.AccountNumber.ShouldBeNull();
        recipient.AccountType.ShouldBe(BrazilianAccountTypeDto.None);
        recipient.UsBankAccount.ShouldBe(new UsBankAccountDto
        {
            AccountNumber = "000123456789",
            AccountType = UsAccountTypeDto.Savings,
            AchRoutingNumber = "021000021",
            BankName = "Example Bank",
            BankAddress = new PaymentAddressDto { Street = "270 Park Avenue", City = "New York", State = "NY", PostalCode = "10017", Country = "US" },
            RecipientAddress = new PaymentAddressDto { Street = "Rua Augusta 100", City = "Lisboa", PostalCode = "1100-053", Country = "PT" }
        });
    }

    [Theory]
    [InlineData("026009593", "CHASUS33", "Lisboa")]
    [InlineData(null, null, null)]
    public void A_us_bank_account_opens_with_its_details_and_saves_them_unchanged(string? wireRoutingNumber, string? bic, string? recipientState)
    {
        // Arrange
        var recipient = new PaymentRecipientDto
        {
            SettlementCurrency = "USD",
            Kind = PaymentAccountKindDto.UsBank,
            RecipientName = "Ana Silva",
            UsBankAccount = new UsBankAccountDto
            {
                AccountNumber = "000123456789",
                AccountType = UsAccountTypeDto.Savings,
                AchRoutingNumber = "021000021",
                WireRoutingNumber = wireRoutingNumber,
                Bic = bic,
                BankName = "Example Bank",
                BankAddress = new PaymentAddressDto { Street = "270 Park Avenue", City = "New York", State = "NY", PostalCode = "10017", Country = "US" },
                RecipientAddress = new PaymentAddressDto { Street = "Rua Augusta 100", City = "Lisboa", State = recipientState, PostalCode = "1100-053", Country = "PT" }
            }
        };

        // Act
        var saved = PaymentAccountFormModel.From(PaymentAccountFormModelData.Details(recipient)).Recipient();

        // Assert
        saved.ShouldBe(recipient);
    }

    [Fact]
    public void An_account_without_optional_recipient_details_opens_with_blank_fields()
    {
        // Arrange
        var details = PaymentAccountFormModelData.Details(new PaymentRecipientDto
        {
            SettlementCurrency = "BRL",
            Kind = PaymentAccountKindDto.Pix,
            RecipientName = "Ana Silva"
        });

        // Act
        var model = PaymentAccountFormModel.From(details);

        // Assert
        model.Label.ShouldBe("Operating account");
        model.RecipientName.ShouldBe("Ana Silva");
        model.Kind.ShouldBe(PaymentAccountKindDto.Pix);
        string[] optional = [model.Iban, model.Bic, model.PixKey, model.Ispb, model.Branch, model.AccountNumber, model.TaxId];
        optional.ShouldBe([.. Enumerable.Repeat(string.Empty, 7)]);
    }

    [Fact]
    public void An_account_with_recipient_details_opens_with_them_filled_in()
    {
        // Arrange
        var details = PaymentAccountFormModelData.Details(new PaymentRecipientDto
        {
            SettlementCurrency = "BRL",
            Kind = PaymentAccountKindDto.BrazilianBank,
            RecipientName = "Ana Silva",
            Iban = "DE89370400440532013000",
            Bic = "COBADEFFXXX",
            PixKey = "ana@example.test",
            PixKeyType = PixKeyTypeDto.Email,
            Ispb = "12345678",
            Branch = "0001",
            AccountNumber = "123456",
            AccountType = BrazilianAccountTypeDto.Savings,
            TaxId = "12345678900"
        });

        // Act
        var model = PaymentAccountFormModel.From(details);

        // Assert
        string[] filled = [model.Iban, model.Bic, model.PixKey, model.Ispb, model.Branch, model.AccountNumber, model.TaxId];
        filled.ShouldBe(["DE89370400440532013000", "COBADEFFXXX", "ana@example.test", "12345678", "0001", "123456", "12345678900"]);
        model.AccountType.ShouldBe(BrazilianAccountTypeDto.Savings);
        model.SettlementCurrency.ShouldBe("BRL");
    }
}
