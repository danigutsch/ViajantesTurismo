using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Protects the masked account summary and the Pix key type boundary of the recipient contract.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class PaymentAccountSummaryMappingTests
{
    [Fact]
    public void A_verified_reviewed_account_is_summarized_with_lifecycle_metadata_and_only_a_masked_identifier()
    {
        // Arrange
        var account = StaffingAwareReviewTestData.DraftAccount();
        account.Review(account.Version, "reviewer", PaymentScenario.Now, PaymentAccountReviewOutcome.Approved).IsSuccess.ShouldBeTrue();
        StaffingAwareReviewTestData.Verify(account, "owner", TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();

        // Act
        var summary = PaymentAccountMappings.ToSummary(account);

        // Assert
        summary.Id.ShouldBe(account.Id);
        summary.Version.ShouldBe(account.Version);
        summary.Label.ShouldBe("EUR account");
        summary.SettlementCurrency.ShouldBe("EUR");
        summary.Kind.ShouldBe(PaymentAccountKindDto.Iban);
        summary.Status.ShouldBe(PaymentAccountStatusDto.Verified);
        summary.RevisionId.ShouldBe(account.Current.Id);
        summary.Revision.ShouldBe(1);
        summary.MaskedIdentifier.ShouldBe(account.Current.Recipient.MaskedIdentifier);
        summary.MaskedIdentifier.ShouldNotContain("DE89370400440532013000", StringComparison.Ordinal);
        summary.CreatedBy.ShouldBe("owner");
        summary.CreatedAt.ShouldBe(PaymentScenario.Now);
        summary.VerifiedBy.ShouldBe("owner");
        summary.VerifiedAt.ShouldBe(PaymentScenario.Now);
        summary.VerificationMethod.ShouldBe(PaymentAccountVerificationMethodDto.BankStatement);
        summary.CheckedAt.ShouldBe(PaymentScenario.Now);
        summary.SelfApproved.ShouldBeTrue();
        summary.ActiveStaffCount.ShouldBe(1);
        summary.ReviewedBy.ShouldBe("reviewer");
        summary.ReviewedAt.ShouldBe(PaymentScenario.Now);
        summary.ReviewOutcome.ShouldBe(PaymentAccountReviewOutcomeDto.Approved);
        summary.RequiresAttention.ShouldBeFalse();
    }

    [Fact]
    public void An_unverified_account_is_summarized_as_a_draft_without_verification_or_review()
    {
        // Arrange
        var account = StaffingAwareReviewTestData.DraftAccount();

        // Act
        var summary = PaymentAccountMappings.ToSummary(account);

        // Assert
        summary.Status.ShouldBe(PaymentAccountStatusDto.Draft);
        summary.VerifiedBy.ShouldBeNull();
        summary.VerifiedAt.ShouldBeNull();
        summary.VerificationMethod.ShouldBe(PaymentAccountVerificationMethodDto.None);
        summary.SelfApproved.ShouldBeFalse();
        summary.ReviewedBy.ShouldBeNull();
        summary.ReviewOutcome.ShouldBe(PaymentAccountReviewOutcomeDto.None);
    }

    [Theory]
    [InlineData(PixKeyTypeDto.None)]
    [InlineData((PixKeyTypeDto)999)]
    public void A_pix_recipient_without_a_key_type_the_contract_defines_is_rejected(PixKeyTypeDto keyType)
    {
        // Arrange
        var recipient = new PaymentRecipientDto
        {
            SettlementCurrency = "BRL",
            Kind = PaymentAccountKindDto.Pix,
            RecipientName = "Recipient",
            PixKey = "payment@example.com",
            PixKeyType = keyType
        };

        // Act
        var result = PaymentAccountMappings.ToRecipient(recipient);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }
}
