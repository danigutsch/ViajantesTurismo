using System.Text;
using SharedKernel.BuildingBlocks;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Protects what the finalized artifact tells the payer for each kind of bank recipient.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class PaymentInstructionArtifactRendererTests
{
    [Theory]
    [InlineData("1234", ">1234<")]
    [InlineData(null, "Not required")]
    public async Task A_brazilian_bank_instruction_states_the_bank_details_and_says_when_no_branch_is_required(string? branch, string expectedBranchText)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var quote = scenario.ApproveQuote(PaymentScenario.Now.AddHours(1));
        var documentId = await scenario.GenerateInstruction(scenario.AddVerifiedBrazilianBankAccount(branch), installment, quote, ct);
        var snapshot = await scenario.Snapshot(documentId, ct);

        // Act
        var rendered = PaymentInstructionArtifactRenderer.Render(scenario.Revision(documentId).Content, snapshot);

        // Assert
        var html = Encoding.UTF8.GetString(rendered);
        html.ShouldBeWellFormedHtmlDocument();
        html.ShouldContain("Payment instructions", StringComparison.Ordinal);
        html.ShouldContain(snapshot.Terms.Reference, StringComparison.Ordinal);
        html.ShouldContain("100.00 EUR", StringComparison.Ordinal);
        html.ShouldContain("500.00 BRL", StringComparison.Ordinal);
        html.ShouldContain("ISPB", StringComparison.Ordinal);
        html.ShouldContain("12345678", StringComparison.Ordinal);
        html.ShouldContain(expectedBranchText, StringComparison.Ordinal);
        html.ShouldContain("123456", StringComparison.Ordinal);
        html.ShouldContain("Checking", StringComparison.Ordinal);
        html.ShouldContain("11122233396", StringComparison.Ordinal);
        html.ShouldNotContain("IBAN", StringComparison.Ordinal);
        html.ShouldNotContain("Pix key", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("026009593", "CHASUS33", 0)]
    [InlineData(null, null, 2)]
    public async Task A_us_bank_instruction_tells_domestic_and_foreign_payers_which_number_to_use(string? wireRoutingNumber, string? bic, int notProvided)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var quote = scenario.ApproveQuote(PaymentScenario.Now.AddHours(1), Currency.Usd);
        var account = scenario.AddVerifiedUsBankAccount(wireRoutingNumber, bic);
        var documentId = await scenario.GenerateInstruction(account, installment, quote, ct);
        var snapshot = await scenario.Snapshot(documentId, ct);

        // Act
        var rendered = PaymentInstructionArtifactRenderer.Render(scenario.Revision(documentId).Content, snapshot);

        // Assert
        var html = Encoding.UTF8.GetString(rendered);
        html.ShouldBeWellFormedHtmlDocument();
        html.ShouldContain("500.00 USD", StringComparison.Ordinal);
        html.ShouldContain("Routing number for ACH transfers", StringComparison.Ordinal);
        html.ShouldContain("021000021", StringComparison.Ordinal);
        html.ShouldContain("Routing number for wire transfers", StringComparison.Ordinal);
        html.ShouldContain(wireRoutingNumber ?? "Not provided", StringComparison.Ordinal);
        html.ShouldContain("SWIFT/BIC for transfers from outside the United States", StringComparison.Ordinal);
        html.ShouldContain(bic ?? "Not provided", StringComparison.Ordinal);
        html.Split("Not provided").Length.ShouldBe(notProvided + 1);
        html.ShouldContain("000123456789", StringComparison.Ordinal);
        html.ShouldContain("Checking", StringComparison.Ordinal);
        html.ShouldContain("Example Bank", StringComparison.Ordinal);
        html.ShouldContain("270 Park Avenue, New York, NY, 10017, United States", StringComparison.Ordinal);
        html.ShouldContain("Rua Augusta 100, Lisboa, 1100-053, Portugal", StringComparison.Ordinal);
        html.ShouldNotContain("IBAN", StringComparison.Ordinal);
    }
}
