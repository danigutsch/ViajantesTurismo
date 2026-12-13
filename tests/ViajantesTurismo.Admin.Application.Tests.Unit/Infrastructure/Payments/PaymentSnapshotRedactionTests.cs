using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Payments;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Payments;

/// <summary>Keeps recipient details and amounts of public payment snapshots out of logs and messages.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.PaymentsCapability)]
public sealed class PaymentSnapshotRedactionTests
{
    /// <summary>One filled instance of every public payment snapshot type.</summary>
    public static TheoryData<object> Snapshots =>
    [
        PaymentStoredShapeData.History,
        PaymentStoredShapeData.History.Schedules[0],
        PaymentStoredShapeData.History.Schedules[0].Installments[0],
        PaymentStoredShapeData.History.Quotes[0],
        PaymentStoredShapeData.History.Receipts[0],
        PaymentStoredShapeData.History.Receipts[0].ProposedAllocations[0],
        PaymentStoredShapeData.History.Reconciliations[0],
        PaymentStoredShapeData.History.Allocations[0],
        PaymentStoredShapeData.History.Releases[0],
        PaymentStoredShapeData.History.Releases[0].Approval,
        PaymentStoredShapeData.History.Refunds[0],
        PaymentStoredShapeData.History.Reversals[0],
        PaymentStoredShapeData.History.RefundCorrections[0],
        PaymentStoredShapeData.History.Reviews[0],
        PaymentStoredShapeData.History.Withdrawals[0],
        PaymentStoredShapeData.Account,
        PaymentStoredShapeData.Account.Revisions[0],
        PaymentStoredShapeData.Account.Revisions[0].Recipient,
        PaymentStoredShapeData.UsBank,
        PaymentStoredShapeData.BankAddress,
        PaymentStoredShapeData.Account.Reviews[0],
        PaymentStoredShapeData.Instruction.Terms,
        PaymentStoredShapeData.Instruction.Terms.Installments[0]
    ];

    [Theory]
    [MemberData(nameof(Snapshots), DisableDiscoveryEnumeration = true)]
    public void A_payment_snapshot_shows_only_its_name_as_text(object snapshot)
    {
        // Arrange
        ArgumentNullException.ThrowIfNull(snapshot);

        // Act
        var text = snapshot.ToString();

        // Assert
        text.ShouldBe($"{snapshot.GetType().Name} [redacted]");
    }

    [Fact]
    public void Every_public_payment_snapshot_type_is_checked_for_redaction()
    {
        // Arrange
        var covered = Snapshots.Select(row => row.Data.GetType().Name).Order(StringComparer.Ordinal).ToArray();

        // Act
        var published = typeof(BookingFinancialState).Assembly.GetExportedTypes()
            .Where(type => type.Namespace?.Contains(".Payment", StringComparison.Ordinal) == true && type.Name.EndsWith("State", StringComparison.Ordinal))
            .Select(type => type.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();

        // Assert
        published.ShouldBe(covered);
    }
}
