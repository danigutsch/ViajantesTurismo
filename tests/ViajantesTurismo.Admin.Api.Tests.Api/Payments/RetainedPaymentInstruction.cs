using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Domain.Shared;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Payments;

/// <summary>Builds one retained euro payment instruction through the domain rules, for HTTP boundary tests.</summary>
internal static class RetainedPaymentInstruction
{
    /// <summary>The synthetic payment reference of the instruction.</summary>
    public const string Reference = "VT-synthetic-reference";

    /// <summary>Gets the instant the instruction was generated.</summary>
    public static DateTimeOffset Now => new(2030, 1, 5, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Freezes the terms of a synthetic booking for a document.</summary>
    /// <param name="documentId">The instruction document.</param>
    /// <returns>The retained snapshot.</returns>
    public static PaymentInstructionSnapshot Snapshot(Guid documentId)
    {
        var tour = EntityBuilders.BuildTour(new TourOptions(
            Schedule: new TourScheduleOptions(new DateTime(2030, 2, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(2030, 2, 7, 0, 0, 0, DateTimeKind.Utc)),
            Pricing: new TourPricingOptions(BasePrice: 99m, RegularBikePrice: 1m, Currency: Currency.Eur)));
        var booking = tour.AddBooking(Guid.CreateVersion7(), TourBookingRequest.CreateSingle(Guid.CreateVersion7(), BikeType.Regular, RoomType.DoubleOccupancy), Now.UtcDateTime).Value;
        var installment = PaymentInstallment.Create(100m, new DateOnly(2030, 1, 10)).Value;
        var draft = tour.DraftBookingPaymentSchedule(booking.Id, 0, 100m, [installment], "owner", Now).Value;
        var approval = FinancialApproval.Create("owner", Now, FinancialReason.InitialObligation, true).Value;
        var version = booking.FinancialHistory?.Version ?? throw new InvalidOperationException("The synthetic booking has no financial history.");
        if (tour.ApproveBookingPaymentSchedule(booking.Id, version, draft, approval, TestStaffing.SoleAdmin).IsFailure)
        {
            throw new InvalidOperationException("The synthetic payment terms could not be approved.");
        }

        var account = PaymentAccount.Create(Guid.CreateVersion7(), "EUR", PaymentRecipientDetails.CreateIban("Recipient", "DE89370400440532013000", "COBADEFFXXX", Currency.Eur).Value, "owner", Now).Value;
        if (account.Verify(account.Version, "owner", Now, PaymentAccountVerificationMethod.BankStatement, Now, true, true, TestStaffing.SoleAdmin).IsFailure)
        {
            throw new InvalidOperationException("The synthetic recipient account could not be verified.");
        }

        var terms = tour.CreateBookingPaymentInstruction(booking.Id, account, [installment.Id], null, Reference, Now).Value;
        return new PaymentInstructionSnapshot(documentId, 1, terms, account.Current.Recipient, "owner", Now);
    }

    /// <summary>Builds the projection of the instruction document.</summary>
    /// <param name="documentId">The instruction document.</param>
    /// <param name="bookingId">The booking it instructs.</param>
    /// <returns>The document projection.</returns>
    public static GetDocumentDto Document(Guid documentId, Guid bookingId) => new()
    {
        Id = documentId,
        BookingId = bookingId,
        Revision = 1,
        TemplateId = "payment-instructions",
        TemplateVersion = "1",
        SourceVersion = "SOURCE-VERSION",
        Status = DocumentStatusDto.DraftGenerated,
        Fields = [],
        CreatedAt = Now.UtcDateTime,
        UpdatedAt = Now.UtcDateTime,
        HasFinalizedArtifact = false,
        RequiresRegeneration = false
    };
}
