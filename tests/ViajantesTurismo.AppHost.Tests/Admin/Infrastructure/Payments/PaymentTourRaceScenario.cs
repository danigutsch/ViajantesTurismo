using SharedKernel.BuildingBlocks;
using SharedKernel.Idempotency;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Bookings.CancelBooking;
using ViajantesTurismo.Admin.Application.Bookings.DeleteBooking;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Application.Tours.UpdateTour;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>Lets a booking command and a payment command on the same booking overtake each other between the read and the write of the other.</summary>
internal sealed class PaymentTourRaceScenario : IAsyncDisposable
{
    private const string Owner = "owner";

    private readonly PostgreSqlPaymentScenario database;
    private readonly PaymentTestSession paymentSession;
    private readonly PaymentTestSession bookingSession;

    private PaymentTourRaceScenario(PostgreSqlPaymentScenario database)
    {
        this.database = database;
        paymentSession = database.Open();
        bookingSession = database.Open();
    }

    /// <summary>Creates a scenario over an empty migrated database.</summary>
    public static async Task<PaymentTourRaceScenario> Create(PostgreSqlTestServerFixture fixture, CancellationToken ct)
    {
        var scenario = new PaymentTourRaceScenario(await PostgreSqlPaymentScenario.Create(fixture, ct));
        await scenario.bookingSession.Migrate(ct);
        return scenario;
    }

    /// <summary>Deletes a booking while its first payment schedule waits to be written, and returns the error of each command.</summary>
    public async Task<(ResultError? Deletion, ResultError? Schedule)> DeleteBeforeFirstScheduleIsWritten(CancellationToken ct)
    {
        var bookingId = await SeedBooking(ct);
        return await Overtake(
            async session => (await session.Send(new DeleteBookingCommand(bookingId), ct)).ErrorDetails,
            async session => (await DraftSchedule(session, bookingId, ct)).ErrorDetails,
            ct);
    }

    /// <summary>Writes the first payment schedule of a booking while the deletion of the booking waits, and returns the error of each command.</summary>
    public async Task<(ResultError? Schedule, ResultError? Deletion)> WriteFirstScheduleBeforeDeletion(CancellationToken ct)
    {
        var bookingId = await SeedBooking(ct);
        return await Overtake(
            async session => (await DraftSchedule(session, bookingId, ct)).ErrorDetails,
            async session => (await session.Send(new DeleteBookingCommand(bookingId), ct)).ErrorDetails,
            ct);
    }

    /// <summary>Cancels a booking while the approval of its payment schedule waits to be written, and returns the error of each command.</summary>
    public async Task<(ResultError? Cancellation, ResultError? Approval)> CancelBeforeScheduleApprovalIsWritten(CancellationToken ct)
    {
        var bookingId = await SeedBooking(ct);
        var schedule = await DraftSchedule(paymentSession, bookingId, ct);
        schedule.IsSuccess.ShouldBeTrue();
        var approval = new ApproveBookingPaymentScheduleCommand(
            bookingId,
            schedule.Value,
            new ApproveFinancialRecordDto { ExpectedVersion = 1, Reason = FinancialReasonDto.InitialObligation, Confirmed = true },
            Owner,
            IdempotencyKey.From("race-approve"));
        return await Overtake(
            async session => (await session.Send(new CancelBookingCommand(bookingId), ct)).ErrorDetails,
            async session => (await session.Send(approval, ct)).ErrorDetails,
            ct);
    }

    /// <summary>Cancels a booking while its payment instructions wait to be written, and returns the error of each command.</summary>
    public async Task<(ResultError? Cancellation, ResultError? Generation)> CancelBeforeInstructionsAreWritten(CancellationToken ct)
    {
        var instructions = PaymentInstructionDraftScenario.Create(database.Clock.GetUtcNow(), withCompanion: false);
        await instructions.Seed(bookingSession, ct);
        return await Overtake(
            async session => (await session.Send(new CancelBookingCommand(instructions.BookingId), ct)).ErrorDetails,
            async session => (await instructions.TryGenerate(session, ct)).ErrorDetails,
            ct);
    }

    /// <summary>Stores a payment schedule after the tour was opened for an edit, then stores that edit, and returns the error of each command.</summary>
    public async Task<(ResultError? Schedule, ResultError? Edit)> DraftScheduleWhileTourIsEdited(CancellationToken ct)
    {
        var tour = CreateTour();
        var bookingId = BookingTestHelpers.AddSingleCustomerBooking(tour).Value.Id;
        await bookingSession.Seed(tour, ct);
        var openedVersion = tour.Version;
        var schedule = await DraftSchedule(paymentSession, bookingId, ct);
        await using var editSession = database.Open();
        var edit = await editSession.Send(new UpdateTourCommand(
            tour.Id, version => version == openedVersion, tour.Identifier, "Edited", tour.Schedule.StartDate, tour.Schedule.EndDate, tour.Pricing.BasePrice,
            tour.Pricing.SingleRoomSupplementPrice, tour.Pricing.RegularBikePrice, tour.Pricing.EBikePrice, tour.Pricing.Currency.Code, [.. tour.IncludedServices],
            tour.Capacity.MinCustomers, tour.Capacity.MaxCustomers), ct);
        return (schedule.ErrorDetails, edit.ErrorDetails);
    }

    /// <summary>Drafts the first payment schedules of two bookings of one tour, both past their reads before either writes, and returns the errors.</summary>
    public async Task<ResultError?[]> DraftSchedulesForTwoBookings(CancellationToken ct)
    {
        var tour = CreateTour();
        var first = BookingTestHelpers.AddSingleCustomerBooking(tour).Value.Id;
        var second = BookingTestHelpers.AddSingleCustomerBooking(tour).Value.Id;
        await using var seed = database.Open();
        await seed.Seed(tour, ct);
        await using var writes = await TableInsertLock.Take(database.ConnectionString, "\"Booking\", \"BookingPaymentHistories\"", ct);
        var firstRun = DraftSchedule(paymentSession, first, ct);
        var secondRun = DraftSchedule(bookingSession, second, ct);
        await writes.WaitForWaiters(2, ct);
        await writes.Commit(ct);
        return [(await firstRun).ErrorDetails, (await secondRun).ErrorDetails];
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await paymentSession.DisposeAsync();
        await bookingSession.DisposeAsync();
        await database.DisposeAsync();
    }

    private static Tour CreateTour() => EntityBuilders.BuildTour(new TourOptions(Pricing: new TourPricingOptions(Currency: Currency.Eur)));

    private async Task<Guid> SeedBooking(CancellationToken ct)
    {
        var tour = CreateTour();
        var booking = BookingTestHelpers.AddSingleCustomerBooking(tour).Value;
        await using var seed = database.Open();
        await seed.Seed(tour, ct);
        return booking.Id;
    }

    private static async Task<Result<Guid>> DraftSchedule(PaymentTestSession session, Guid bookingId, CancellationToken ct) =>
        await session.Send(
            new DraftBookingPaymentScheduleCommand(
                bookingId,
                new CreatePaymentScheduleDto
                {
                    ExpectedVersion = 0,
                    ObligationEuro = 100m,
                    Installments = [new PaymentInstallmentDto { EuroAmount = 100m, DueDate = new DateOnly(2030, 1, 10) }]
                },
                Owner,
                IdempotencyKey.From("race-draft")),
            ct);

    private async Task<(ResultError? First, ResultError? Overtaken)> Overtake(
        Func<PaymentTestSession, Task<ResultError?>> first, Func<PaymentTestSession, Task<ResultError?>> overtaken, CancellationToken ct)
    {
        var pause = new BookingSavePauseInterceptor();
        await using var overtakenSession = database.Open(pause);
        var waiting = overtaken(overtakenSession);
        _ = await Task.WhenAny(pause.Reached, waiting).WaitAsync(ct);
        var committed = await first(bookingSession);
        pause.Release();
        return (committed, await waiting);
    }
}
