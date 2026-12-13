using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Payments;

/// <summary>Protects the rules for allocating approved credit to installments and releasing it again.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class FinancialAllocationRuleTests
{
    [Theory]
    [InlineData("reason-is-not-an-allocation")]
    [InlineData("pending-receipt")]
    [InlineData("reversed-receipt")]
    [InlineData("nothing-selected")]
    [InlineData("duplicate-installment")]
    [InlineData("above-installment-balance")]
    [InlineData("above-available-credit")]
    public void Credit_is_allocated_only_from_a_reconciled_receipt_within_its_free_credit_and_the_installment_balance(string invalid)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installments = FinancialHistoryTestData.ApproveSchedule(scenario, 60m, 40m);
        var settled = installments[0];
        var open = installments[1];
        var reconciled = scenario.RecordReceipt(80m, 0m, settled);
        FinancialHistoryTestData.Reconcile(scenario, reconciled, 80m, null, FinancialHistoryTestData.Select(settled.Id, 60m));
        var pending = scenario.RecordReceipt(10m, 0m, open);
        var reversed = scenario.RecordReceipt(10m, 0m, open);
        FinancialHistoryTestData.Reconcile(scenario, reversed, 10m, null);
        scenario.Tour.ReverseBookingReceipt(scenario.Booking.Id, scenario.History.Version, reversed, FinancialHistoryTestData.Approval(FinancialReason.ReceiptError)).IsSuccess.ShouldBeTrue();
        var receipt = invalid switch
        {
            "pending-receipt" => pending,
            "reversed-receipt" => reversed,
            _ => reconciled
        };
        IReadOnlyList<InstallmentAllocation> selections = invalid switch
        {
            "nothing-selected" => [],
            "duplicate-installment" => [FinancialHistoryTestData.Select(open.Id, 5m), FinancialHistoryTestData.Select(open.Id, 5m)],
            "above-installment-balance" => [FinancialHistoryTestData.Select(settled.Id, 0.01m)],
            "above-available-credit" => [FinancialHistoryTestData.Select(open.Id, 20.01m)],
            _ => [FinancialHistoryTestData.Select(open.Id, 10m)]
        };
        var reason = invalid == "reason-is-not-an-allocation" ? FinancialReason.MismatchedReceipt : FinancialReason.AllocationSelected;
        var version = scenario.History.Version;

        // Act
        var result = scenario.Tour.AllocateBookingPayment(scenario.Booking.Id, version, receipt, selections, FinancialHistoryTestData.Approval(reason));

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["allocations"]);
        scenario.History.GetInstallmentAllocatedCredit(open.Id).ShouldBe(0m);
        scenario.History.GetReceiptUnallocatedCredit(reconciled).ShouldBe(20m);
        scenario.History.Version.ShouldBe(version);
    }

    [Fact]
    public void Allocating_free_credit_settles_the_selected_installment_and_is_audited_as_an_explicit_selection()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installments = FinancialHistoryTestData.ApproveSchedule(scenario, 60m, 40m);
        var receipt = scenario.RecordReceipt(80m, 0m, installments[0]);
        FinancialHistoryTestData.Reconcile(scenario, receipt, 80m, null, FinancialHistoryTestData.Select(installments[0].Id, 60m));
        scenario.History.ClearDomainEvents();

        // Act
        var result = scenario.Tour.AllocateBookingPayment(scenario.Booking.Id, scenario.History.Version, receipt,
            [FinancialHistoryTestData.Select(installments[1].Id, 20m)], FinancialHistoryTestData.Approval(FinancialReason.AllocationSelected));

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.History.GetInstallmentAllocatedCredit(installments[1].Id).ShouldBe(20m);
        scenario.History.OutstandingFor(installments[1].Id).ShouldBe(20m);
        scenario.History.GetReceiptUnallocatedCredit(receipt).ShouldBe(0m);
        scenario.Booking.RemainingBalance.ShouldBe(20m);
        var recorded = scenario.History.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<FinancialLifecycleDomainEvent>();
        recorded.Operation.ShouldBe("CreditAllocated");
        recorded.Reason.ShouldBe(FinancialReason.AllocationSelected);
        recorded.TargetId.ShouldBe(receipt);
    }

    [Theory]
    [InlineData("reason-is-not-an-allocation")]
    [InlineData("nothing-selected")]
    [InlineData("duplicate-allocation")]
    [InlineData("unknown-allocation")]
    [InlineData("above-remaining-allocation")]
    public void Only_existing_allocations_can_be_released_and_never_beyond_what_remains_of_them(string invalid)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var receipt = scenario.RecordReceipt(100m, 0m, installment);
        FinancialHistoryTestData.Reconcile(scenario, receipt, 100m, null, FinancialHistoryTestData.Select(installment.Id, 60m));
        var allocation = scenario.History.ExportState().Allocations.ShouldHaveSingleItem().Id;
        IReadOnlyList<InstallmentAllocation> releases = invalid switch
        {
            "nothing-selected" => [],
            "duplicate-allocation" => [FinancialHistoryTestData.Select(allocation, 10m), FinancialHistoryTestData.Select(allocation, 10m)],
            "unknown-allocation" => [FinancialHistoryTestData.Select(Guid.CreateVersion7(), 10m)],
            "above-remaining-allocation" => [FinancialHistoryTestData.Select(allocation, 60.01m)],
            _ => [FinancialHistoryTestData.Select(allocation, 10m)]
        };
        var reason = invalid == "reason-is-not-an-allocation" ? FinancialReason.ReceiptError : FinancialReason.AllocationSelected;
        var version = scenario.History.Version;

        // Act
        var result = scenario.Tour.ReleaseBookingPaymentAllocations(scenario.Booking.Id, version, releases, FinancialHistoryTestData.Approval(reason));

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["releasedAllocations"]);
        scenario.History.GetAllocationActiveCredit(allocation).ShouldBe(60m);
        scenario.History.ExportState().Releases.ShouldBeEmpty();
        scenario.History.Version.ShouldBe(version);
    }

    [Fact]
    public void Releasing_part_of_an_allocation_returns_that_credit_to_the_receipt_and_caps_later_releases()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var receipt = scenario.RecordReceipt(100m, 0m, installment);
        FinancialHistoryTestData.Reconcile(scenario, receipt, 100m, null, FinancialHistoryTestData.Select(installment.Id, 60m));
        var allocation = scenario.History.ExportState().Allocations.ShouldHaveSingleItem().Id;
        scenario.History.ClearDomainEvents();

        // Act
        var released = scenario.Tour.ReleaseBookingPaymentAllocations(scenario.Booking.Id, scenario.History.Version,
            [FinancialHistoryTestData.Select(allocation, 25m)], FinancialHistoryTestData.Approval(FinancialReason.AllocationSelected));
        var beyondRemainder = scenario.Tour.ReleaseBookingPaymentAllocations(scenario.Booking.Id, scenario.History.Version,
            [FinancialHistoryTestData.Select(allocation, 35.01m)], FinancialHistoryTestData.Approval(FinancialReason.AllocationSelected));

        // Assert
        released.IsSuccess.ShouldBeTrue();
        released.Value.ShouldBe(scenario.Booking.Id);
        beyondRemainder.Status.ShouldBe(ResultStatus.Invalid);
        scenario.History.GetAllocationActiveCredit(allocation).ShouldBe(35m);
        scenario.History.GetReceiptUnallocatedCredit(receipt).ShouldBe(65m);
        scenario.Booking.RemainingBalance.ShouldBe(65m);
        var recorded = scenario.History.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<FinancialLifecycleDomainEvent>();
        recorded.Operation.ShouldBe("AllocationsReleased");
        recorded.TargetId.ShouldBe(scenario.Booking.Id);
        BookingFinancialHistory.Restore(scenario.History.ExportState()).IsSuccess.ShouldBeTrue();
    }
}
