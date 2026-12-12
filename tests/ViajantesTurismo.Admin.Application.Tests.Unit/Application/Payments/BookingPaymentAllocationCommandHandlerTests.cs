using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Protects explicit release and re-selection of receipt credit after terms are replaced; credit never moves on its own.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class BookingPaymentAllocationCommandHandlerTests
{
    [Fact]
    public async Task Releasing_a_historical_allocation_returns_its_credit_to_the_receipt_and_leaves_the_new_terms_unpaid()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var replaced = BookingPaymentTestData.ReplacePaidSchedule(scenario);
        var handler = new ReleaseBookingPaymentAllocationsCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = PaymentApplicationInputs.Credit(scenario.HistoryVersion, FinancialReasonDto.AllocationSelected,
            [PaymentApplicationInputs.Allocation(replaced.HistoricalAllocationId, 100m)]);
        var command = new ReleaseBookingPaymentAllocationsCommand(scenario.BookingId, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Payments.History.GetReceiptUnallocatedEuro(replaced.ReceiptId).ShouldBe(100m);
        scenario.Payments.Booking.RemainingBalance.ShouldBe(80m);
        scenario.Histories.SavedBookingIds.ShouldBe([scenario.BookingId]);
    }

    [Theory]
    [InlineData(PaymentApplicationInputs.UndefinedReason, 100, true, "reason")]
    [InlineData(FinancialReasonDto.AllocationSelected, 0, true, "allocation")]
    [InlineData(FinancialReasonDto.AllocationSelected, 100, false, "approval")]
    public async Task A_release_with_an_invalid_reason_amount_or_confirmation_keeps_the_historical_allocation(
        FinancialReasonDto reason, decimal amount, bool confirmed, string expectedField)
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var replaced = BookingPaymentTestData.ReplacePaidSchedule(scenario);
        var handler = new ReleaseBookingPaymentAllocationsCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = PaymentApplicationInputs.Credit(scenario.HistoryVersion, reason, [PaymentApplicationInputs.Allocation(replaced.HistoricalAllocationId, amount)], confirmed);
        var command = new ReleaseBookingPaymentAllocationsCommand(scenario.BookingId, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([expectedField]);
        scenario.Payments.History.GetReceiptUnallocatedEuro(replaced.ReceiptId).ShouldBe(0m);
        scenario.Histories.SavedBookingIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task Allocating_released_credit_settles_the_replacement_installment_and_keeps_the_excess_unallocated()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var replaced = BookingPaymentTestData.ReplacePaidSchedule(scenario);
        BookingPaymentTestData.ReleaseAllocation(scenario, replaced.HistoricalAllocationId);
        var handler = new AllocateBookingPaymentCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = PaymentApplicationInputs.Credit(scenario.HistoryVersion, FinancialReasonDto.AllocationSelected,
            [PaymentApplicationInputs.Allocation(replaced.ReplacementInstallmentId, 80m)]);
        var command = new AllocateBookingPaymentCommand(scenario.BookingId, replaced.ReceiptId, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Payments.Booking.RemainingBalance.ShouldBe(0m);
        scenario.Payments.History.UnallocatedEuroCredit.ShouldBe(20m);
        scenario.Histories.SavedBookingIds.ShouldBe([scenario.BookingId]);
    }

    [Theory]
    [InlineData(PaymentApplicationInputs.UndefinedReason, 80, true, "reason")]
    [InlineData(FinancialReasonDto.AllocationSelected, -1, true, "allocation")]
    [InlineData(FinancialReasonDto.AllocationSelected, 80, false, "approval")]
    public async Task An_allocation_with_an_invalid_reason_amount_or_confirmation_leaves_the_replacement_installment_unpaid(
        FinancialReasonDto reason, decimal amount, bool confirmed, string expectedField)
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var replaced = BookingPaymentTestData.ReplacePaidSchedule(scenario);
        BookingPaymentTestData.ReleaseAllocation(scenario, replaced.HistoricalAllocationId);
        var handler = new AllocateBookingPaymentCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = PaymentApplicationInputs.Credit(scenario.HistoryVersion, reason, [PaymentApplicationInputs.Allocation(replaced.ReplacementInstallmentId, amount)], confirmed);
        var command = new AllocateBookingPaymentCommand(scenario.BookingId, replaced.ReceiptId, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([expectedField]);
        scenario.Payments.Booking.RemainingBalance.ShouldBe(80m);
        scenario.Histories.SavedBookingIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task Allocating_more_credit_than_the_receipt_holds_is_refused()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var replaced = BookingPaymentTestData.ReplacePaidSchedule(scenario);
        var handler = new AllocateBookingPaymentCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = PaymentApplicationInputs.Credit(scenario.HistoryVersion, FinancialReasonDto.AllocationSelected,
            [PaymentApplicationInputs.Allocation(replaced.ReplacementInstallmentId, 80m)]);
        var command = new AllocateBookingPaymentCommand(scenario.BookingId, replaced.ReceiptId, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Payments.Booking.RemainingBalance.ShouldBe(80m);
        scenario.Histories.SavedBookingIds.ShouldBeEmpty();
    }
}
