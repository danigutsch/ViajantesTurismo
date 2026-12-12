using TestTraits = ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.TestTraits;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(SharedKernel.Testing.TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.PaymentsCapability)]
public sealed class FinancialHistoryDeletionTests
{
    [Fact]
    public void Pending_booking_with_receipts_cannot_be_removed()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        scenario.RecordReceipt(1m, 0m, installment);

        // Act
        var result = scenario.Tour.RemoveBooking(scenario.Booking.Id);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Booking.FinancialHistory.ShouldNotBeNull();
        scenario.Booking.HasFinancialHistory.ShouldBeTrue();
        scenario.Tour.Bookings.Count.ShouldBe(1);
    }

    [Fact]
    public void Pending_booking_with_receipts_reports_that_it_cannot_be_removed()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        scenario.RecordReceipt(1m, 0m, installment);

        // Act
        var canBeRemoved = scenario.Booking.CanBeRemoved;

        // Assert
        scenario.Booking.IsPending.ShouldBeTrue();
        canBeRemoved.ShouldBeFalse();
    }

    [Fact]
    public void Parent_tour_can_retire_and_retain_a_cancelled_booking_receipt()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        scenario.RecordReceipt(1m, 0m, installment);
        scenario.Tour.CancelBooking(scenario.Booking.Id).IsSuccess.ShouldBeTrue();

        // Act
        var result = scenario.Tour.Retire(Guid.CreateVersion7(), "admin-subject", PaymentScenario.Now);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Tour.IsRetired.ShouldBeTrue();
        scenario.Tour.Bookings.ShouldHaveSingleItem().ShouldBeSameAs(scenario.Booking);
        scenario.Booking.FinancialHistory.ShouldNotBeNull();
        scenario.Booking.HasFinancialHistory.ShouldBeTrue();
        scenario.History.ExportState().Receipts.Length.ShouldBe(1);
    }
}
