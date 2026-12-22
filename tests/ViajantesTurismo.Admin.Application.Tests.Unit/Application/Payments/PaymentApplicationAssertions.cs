using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Assertions on what a payment command left in the payment application's stores.</summary>
internal static class PaymentApplicationAssertions
{
    /// <summary>Asserts that the instruction is still the generated draft and that only its generation was audited.</summary>
    public static void ShouldHaveOnlyGenerated(this PaymentApplicationScenario scenario, Guid documentId)
    {
        scenario.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
        scenario.Instructions.Audits.ShouldHaveSingleItem().Operation.ShouldBe(PaymentInstructionAuditOperation.Generated);
    }

    /// <summary>Asserts that no instruction document was stored and nothing was audited.</summary>
    public static void ShouldHaveGeneratedNothing(this PaymentApplicationScenario scenario)
    {
        scenario.Documents.AddedDocuments.ShouldBeEmpty();
        scenario.Instructions.Audits.ShouldBeEmpty();
    }

    /// <summary>Asserts that the only saved account is this one and that its current revision can no longer be delivered.</summary>
    public static void ShouldHaveSavedAsUndeliverable(this PaymentApplicationScenario scenario, PaymentAccount account)
    {
        account.CanDeliver(account.Current.Id).ShouldBeFalse();
        scenario.Accounts.Saved.ShouldHaveSingleItem().ShouldBeSameAs(account);
    }

    /// <summary>Asserts the revision status and that no disposition was recorded.</summary>
    public static void ShouldHaveNoDisposition(this PaymentApplicationScenario scenario, Guid documentId, DocumentLifecycleStatus status)
    {
        scenario.Revision(documentId).Status.ShouldBe(status);
        scenario.DispositionHistory.Entries.ShouldBeEmpty();
    }
}
