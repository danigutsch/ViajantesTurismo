using JetBrains.Annotations;
using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Context;

[UsedImplicitly]
public sealed class BookingContext
{
    public required Booking Booking
    {
        get; set;
    }

    public Result<Booking>? BookingCreationResult
    {
        get; set;
    }
    public Result? BookingOperationResult
    {
        get; set;
    }
    public Result<BookingCustomer>? BookingCustomerResult
    {
        get; set;
    }

    /// <summary>Gets the names of the methods that <see cref="Booking"/> exposes publicly, once a step has looked.</summary>
    public IReadOnlyCollection<string> PublicBookingMethods { get; set; } = [];

    /// <summary>Starting state: a pending booking on the current tour; by default one rider in a double room.</summary>
    public void HavePending(TourContext tourContext, TourBookingRequest? request = null)
    {
        ArgumentNullException.ThrowIfNull(tourContext);
        Booking = tourContext.AddBooking(request ?? BookingRequests.For()).ShouldBeSuccess();
        Booking.Status.ShouldBe(BookingStatus.Pending);
    }

    /// <summary>Starting state: a confirmed booking on the current tour.</summary>
    public void HaveConfirmed(TourContext tourContext, TourBookingRequest? request = null)
    {
        HavePending(tourContext, request);
        tourContext.Tour.ConfirmBooking(Booking.Id).ShouldBeSuccess();
        Booking.Status.ShouldBe(BookingStatus.Confirmed);
    }

    /// <summary>Starting state: a cancelled booking on the current tour.</summary>
    public void HaveCancelled(TourContext tourContext)
    {
        HavePending(tourContext);
        tourContext.Tour.CancelBooking(Booking.Id).ShouldBeSuccess();
        Booking.Status.ShouldBe(BookingStatus.Cancelled);
    }

    /// <summary>Starting state: a completed booking on the current tour.</summary>
    public void HaveCompleted(TourContext tourContext)
    {
        ArgumentNullException.ThrowIfNull(tourContext);
        HaveConfirmed(tourContext);
        tourContext.Tour.CompleteBooking(Booking.Id).ShouldBeSuccess();
        Booking.Status.ShouldBe(BookingStatus.Completed);
    }

    public void RecordAndApproveCredit(Tour tour, decimal amount)
    {
        ArgumentNullException.ThrowIfNull(tour);
        var now = new DateTimeOffset(2030, 1, 5, 12, 0, 0, TimeSpan.Zero);
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var installment = PaymentInstallment.Create(Booking.TotalPrice, today).Value;
        var schedule = tour.DraftBookingPaymentSchedule(Booking.Id, 0, Booking.TotalPrice, [installment], "admin", now).Value;
        tour.ApproveBookingPaymentSchedule(Booking.Id, Booking.FinancialHistory.ShouldNotBeNull().Version, schedule,
            FinancialApproval.Create("admin", now, FinancialReason.InitialObligation, true).Value, TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        InstallmentAllocation[] allocations = [InstallmentAllocation.Create(installment.Id, amount).Value];
        var receipt = tour.RecordBookingReceipt(Booking.Id, Booking.FinancialHistory.Version,
            ReceiptSettlement.Create(Currency.Eur, amount, 0).Value, today, now, PaymentMethod.Cash, "receipt", allocations, "operator", now, today).Value;
        var reconciliation = tour.DraftBookingReceiptReconciliation(Booking.Id, Booking.FinancialHistory.Version,
            receipt, amount, null, allocations, "admin", now).Value;
        tour.ApproveBookingReceiptReconciliation(Booking.Id, Booking.FinancialHistory.Version, reconciliation,
            FinancialApproval.Create("admin", now, FinancialReason.MismatchedReceipt, true).Value, TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
    }
}
