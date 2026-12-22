using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Domain.Shared;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

/// <summary>Builds a tour with one single-rider booking for payment-account tests.</summary>
internal sealed class PaymentScenario
{
    /// <summary>Fixed UTC instant used as the current time in scenarios.</summary>
    public static DateTimeOffset Now => new(2030, 1, 5, 12, 0, 0, TimeSpan.Zero);
    /// <summary>Fixed installment due date used in scenarios.</summary>
    public static DateOnly DueDate => new(2030, 1, 10);
    /// <summary>The tour holding the booking.</summary>
    public Tour Tour
    {
        get;
    }
    /// <summary>The booking whose financial history is exercised.</summary>
    public Booking Booking
    {
        get;
    }
    /// <summary>The booking financial history; throws when it has not been created.</summary>
    public BookingFinancialHistory History => Booking.FinancialHistory ?? throw new InvalidOperationException("Financial history has not been created.");

    /// <summary>Creates a tour priced in euros and adds one regular-bike, double-occupancy booking.</summary>
    public PaymentScenario() : this(Currency.Eur)
    {
    }

    /// <summary>Creates a tour priced in the given currency and adds one regular-bike, double-occupancy booking.</summary>
    public PaymentScenario(Currency currency)
    {
        Tour = EntityBuilders.BuildTour(new TourOptions(
            Schedule: new TourScheduleOptions(new DateTime(2030, 2, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(2030, 2, 7, 0, 0, 0, DateTimeKind.Utc)),
            Pricing: new TourPricingOptions(BasePrice: 99m, RegularBikePrice: 1m, Currency: currency)));
        Booking = Tour.AddBooking(Guid.CreateVersion7(), TourBookingRequest.CreateSingle(Guid.CreateVersion7(), BikeType.Regular, RoomType.DoubleOccupancy), Now.UtcDateTime).Value;
    }

    /// <summary>A EUR booking with an approved one-installment schedule.</summary>
    public static (PaymentScenario Scenario, PaymentInstallment Installment) WithApprovedSchedule(decimal amount = 100m)
    {
        var scenario = new PaymentScenario();
        return (scenario, scenario.ApproveSchedule(amount));
    }

    /// <summary>A EUR booking with an approved 100 EUR schedule and one receipt recorded against it.</summary>
    public static (PaymentScenario Scenario, PaymentInstallment Installment, Guid ReceiptId) WithReceipt(decimal gross, decimal fees)
    {
        var (scenario, installment) = WithApprovedSchedule();
        return (scenario, installment, scenario.RecordReceipt(gross, fees, installment));
    }

    /// <summary>Drafts and approves a one-installment payment schedule and returns that installment.</summary>
    public PaymentInstallment ApproveSchedule(decimal amount = 100m)
    {
        var installment = PaymentInstallment.Create(amount, DueDate).Value;
        var draft = Tour.DraftBookingPaymentSchedule(Booking.Id, Booking.FinancialHistory?.Version ?? 0, amount, [installment], "owner", Now).Value;
        Tour.ApproveBookingPaymentSchedule(Booking.Id, History.Version, draft, FinancialApproval.Create("owner", Now, FinancialReason.InitialObligation, true).Value, TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        return installment;
    }
    /// <summary>Records a receipt in the tour's currency, allocated to the installment, capped at its amount, and returns the receipt id.</summary>
    public Guid RecordReceipt(decimal gross, decimal fees, PaymentInstallment installment)
    {
        return Tour.RecordBookingReceipt(Booking.Id, History.Version, ReceiptSettlement.Create(Tour.Pricing.Currency, gross, fees).Value,
            new DateOnly(2030, 1, 5), Now, PaymentMethod.BankTransfer, "receipt", [InstallmentAllocation.Create(installment.Id, Math.Min(gross, installment.Amount)).Value], "owner", Now, new DateOnly(2030, 1, 5)).Value;
    }
    /// <summary>Drafts a reconciliation of the receipt against the allocations and approves it as the sole administrator; throws when the starting state cannot be reached.</summary>
    public void ApproveReconciliation(Guid receipt, decimal credit, Guid? quote, IReadOnlyList<InstallmentAllocation> allocations, FinancialReason reason)
    {
        var reconciliation = Tour.DraftBookingReceiptReconciliation(Booking.Id, History.Version, receipt, credit, quote, allocations, "owner", Now).Value;
        var approved = Tour.ApproveBookingReceiptReconciliation(Booking.Id, History.Version, reconciliation,
            FinancialApproval.Create("owner", Now, reason, true).Value, TestStaffing.SoleAdmin);
        if (approved.IsFailure)
        {
            throw new InvalidOperationException("The reconciliation could not be approved.");
        }
    }
}
