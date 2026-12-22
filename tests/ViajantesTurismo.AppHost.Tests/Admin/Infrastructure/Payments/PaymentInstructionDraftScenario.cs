using SharedKernel.BuildingBlocks;
using SharedKernel.Idempotency;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>Seeds a booking with an approved schedule and a verified recipient, and generates its payment instructions as <c>owner</c>.</summary>
internal sealed class PaymentInstructionDraftScenario
{
    /// <summary>The synthetic subject who creates the schedule, the recipient and the instructions.</summary>
    internal const string Owner = "owner";

    /// <summary>The synthetic subject of a second staff member.</summary>
    internal const string Reviewer = "reviewer";

    private readonly Tour _tour;
    private readonly PaymentAccount _account;
    private readonly PaymentInstallment _installment;

    private PaymentInstructionDraftScenario(Tour tour, Booking booking, PaymentAccount account, PaymentInstallment installment)
    {
        _tour = tour;
        _account = account;
        _installment = installment;
        BookingId = booking.Id;
        PrincipalCustomerId = booking.PrincipalCustomer.CustomerId;
        CompanionCustomerId = booking.CompanionCustomer?.CustomerId;
    }

    /// <summary>Gets the booking the instructions are generated for.</summary>
    internal Guid BookingId
    {
        get;
    }

    /// <summary>Gets the principal traveler of the booking.</summary>
    internal Guid PrincipalCustomerId
    {
        get;
    }

    /// <summary>Gets the companion of the booking, when it has one.</summary>
    internal Guid? CompanionCustomerId
    {
        get;
    }

    /// <summary>Gets the recipient account.</summary>
    internal Guid AccountId => _account.Id;

    /// <summary>Gets the version of the recipient account when it was stored.</summary>
    internal long AccountVersion => _account.Version;

    /// <summary>Builds the booking, its approved schedule and its verified recipient at the given instant; nothing is stored yet.</summary>
    internal static PaymentInstructionDraftScenario Create(DateTimeOffset now, bool withCompanion)
    {
        var tour = EntityBuilders.BuildTour(new TourOptions(Pricing: new TourPricingOptions(Currency: Currency.Eur)));
        var booking = (withCompanion ? BookingTestHelpers.AddDoubleCustomerBooking(tour, null) : BookingTestHelpers.AddSingleCustomerBooking(tour)).Value;
        var installment = PaymentInstallment.Create(100m, new DateOnly(2030, 1, 10)).Value;
        var schedule = tour.DraftBookingPaymentSchedule(booking.Id, 0, 100m, [installment], Owner, now).Value;
        tour.ApproveBookingPaymentSchedule(booking.Id, booking.FinancialHistory?.Version ?? 0, schedule,
            FinancialApproval.Create(Owner, now, FinancialReason.InitialObligation, true).Value, TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        var recipient = PaymentRecipientDetails.CreateIban("Recipient", "DE89370400440532013000", "COBADEFFXXX", Currency.Eur).Value;
        var account = PaymentAccount.Create(Guid.CreateVersion7(), "Recipient", recipient, Owner, now).Value;
        account.Verify(account.Version, Owner, now, PaymentAccountVerificationMethod.BankStatement, now, true, true, TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        return new PaymentInstructionDraftScenario(tour, booking, account, installment);
    }

    /// <summary>Adds a second booking to the same tour, with no payment schedule, and returns its identifier; call it before <see cref="Seed" />.</summary>
    internal Guid AddUnscheduledBooking() => BookingTestHelpers.AddSingleCustomerBooking(_tour).Value.Id;

    /// <summary>Migrates the database and stores the booking and the recipient.</summary>
    internal async Task Seed(PaymentTestSession session, CancellationToken ct)
    {
        await session.Migrate(ct);
        await session.Seed(_tour, ct);
        await session.SeedAccount(_account, ct);
    }

    /// <summary>Generates the payment instructions of the booking as <see cref="Owner" /> and returns the document identifier.</summary>
    internal async Task<Guid> Generate(PaymentTestSession session, CancellationToken ct)
    {
        var generated = await TryGenerate(session, ct);
        generated.IsSuccess.ShouldBeTrue();
        return generated.Value;
    }

    /// <summary>Sends the generation of the payment instructions as <see cref="Owner" /> and returns its outcome.</summary>
    internal async Task<SharedKernel.Results.Result<Guid>> TryGenerate(PaymentTestSession session, CancellationToken ct) =>
        await session.Send(Generation("draft-scenario-generate"), ct);

    /// <summary>The generation of the first payment instructions as <see cref="Owner" /> under an operation key.</summary>
    internal GeneratePaymentInstructionsCommand Generation(string key) => new(
        BookingId,
        null,
        new GeneratePaymentInstructionsDto
        {
            ExpectedVersion = _tour.Bookings.Single(item => item.Id == BookingId).FinancialHistory?.Version ?? 0,
            AccountId = _account.Id,
            ExpectedAccountVersion = _account.Version,
            InstallmentIds = [_installment.Id]
        },
        Owner,
        IdempotencyKey.From(key));

    /// <summary>
    /// Regenerates the payment instructions as <see cref="Owner" /> after <see cref="Reviewer" /> requested changes to the
    /// current revision, and returns the identifier of the replacement revision.
    /// </summary>
    internal async Task<Guid> Regenerate(PaymentTestSession session, Guid documentId, CancellationToken ct)
    {
        var read = await session.Instructions.GetById(documentId, ct);
        var review = await session.Instructions.Review(documentId,
            new ReviewPaymentInstructionsDto { ExpectedDocumentVersion = read.ShouldNotBeNull().DocumentVersion, ChangesRequested = true },
            Reviewer, IdempotencyKey.From("draft-scenario-review"), ct);
        review.IsSuccess.ShouldBeTrue();
        var reviewed = await session.Instructions.GetById(documentId, ct);
        var booking = _tour.Bookings.Single(item => item.Id == BookingId);
        var regenerated = await session.Send(new GeneratePaymentInstructionsCommand(BookingId, documentId,
            new GeneratePaymentInstructionsDto
            {
                ExpectedVersion = booking.FinancialHistory?.Version ?? 0,
                AccountId = _account.Id,
                ExpectedAccountVersion = _account.Version,
                InstallmentIds = [_installment.Id],
                ExpectedDocumentVersion = reviewed.ShouldNotBeNull().DocumentVersion
            }, Owner, IdempotencyKey.From("draft-scenario-regenerate")), ct);
        regenerated.IsSuccess.ShouldBeTrue();
        return regenerated.Value;
    }

    /// <summary>Approves the instructions as <see cref="Owner" />, who also created them, and returns the outcome.</summary>
    internal static async Task<SharedKernel.Results.Result<Guid>> ApproveAsOwner(PaymentTestSession session, Guid documentId, CancellationToken ct)
    {
        var read = await session.Instructions.GetById(documentId, ct);
        var instruction = read.ShouldNotBeNull();
        return await session.Instructions.Change(documentId,
            new UpdatePaymentInstructionsDto { ExpectedDocumentVersion = instruction.DocumentVersion, Confirmed = true, Reason = FinancialReasonDto.InstructionApproved },
            Owner, IdempotencyKey.From("draft-scenario-approve"), PaymentInstructionAuditOperation.Approved, ct);
    }
}
