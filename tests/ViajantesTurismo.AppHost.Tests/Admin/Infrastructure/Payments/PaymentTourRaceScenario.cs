using SharedKernel.BuildingBlocks;
using SharedKernel.Idempotency;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Bookings.CancelBooking;
using ViajantesTurismo.Admin.Application.Bookings.DeleteBooking;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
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
            "\"BookingPaymentHistories\"",
            async () => (await bookingSession.Send(new DeleteBookingCommand(bookingId), ct)).ErrorDetails,
            async () => (await DraftSchedule(bookingId, ct)).ErrorDetails,
            ct);
    }

    /// <summary>Writes the first payment schedule of a booking while the deletion of the booking waits, and returns the error of each command.</summary>
    public async Task<(ResultError? Schedule, ResultError? Deletion)> WriteFirstScheduleBeforeDeletion(CancellationToken ct)
    {
        var bookingId = await SeedBooking(ct);
        return await Overtake(
            "\"Booking\"",
            async () => (await DraftSchedule(bookingId, ct)).ErrorDetails,
            async () => (await bookingSession.Send(new DeleteBookingCommand(bookingId), ct)).ErrorDetails,
            ct);
    }

    /// <summary>Cancels a booking while the approval of its payment schedule waits to be written, and returns the error of each command.</summary>
    public async Task<(ResultError? Cancellation, ResultError? Approval)> CancelBeforeScheduleApprovalIsWritten(CancellationToken ct)
    {
        var bookingId = await SeedBooking(ct);
        var schedule = await DraftSchedule(bookingId, ct);
        schedule.IsSuccess.ShouldBeTrue();
        await using var approvalSession = database.Open();
        var approval = new ApproveBookingPaymentScheduleCommand(
            bookingId,
            schedule.Value,
            new ApproveFinancialRecordDto { ExpectedVersion = 1, Reason = FinancialReasonDto.InitialObligation, Confirmed = true },
            Owner,
            IdempotencyKey.From("race-approve"));
        return await Overtake(
            "\"BookingPaymentHistories\"",
            async () => (await bookingSession.Send(new CancelBookingCommand(bookingId), ct)).ErrorDetails,
            async () => (await approvalSession.Send(approval, ct)).ErrorDetails,
            ct);
    }

    /// <summary>Cancels a booking while its payment instructions wait to be written, and returns the error of each command.</summary>
    public async Task<(ResultError? Cancellation, ResultError? Generation)> CancelBeforeInstructionsAreWritten(CancellationToken ct)
    {
        var instructions = PaymentInstructionDraftScenario.Create(database.Clock.GetUtcNow(), withCompanion: false);
        await instructions.Seed(bookingSession, ct);
        return await Overtake(
            "\"DocumentLineages\", \"DocumentDrafts\"",
            async () => (await bookingSession.Send(new CancelBookingCommand(instructions.BookingId), ct)).ErrorDetails,
            async () => (await instructions.TryGenerate(paymentSession, ct)).ErrorDetails,
            ct);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await paymentSession.DisposeAsync();
        await bookingSession.DisposeAsync();
        await database.DisposeAsync();
    }

    private async Task<Guid> SeedBooking(CancellationToken ct)
    {
        var tour = EntityBuilders.BuildTour(new TourOptions(Pricing: new TourPricingOptions(Currency: Currency.Eur)));
        var booking = BookingTestHelpers.AddSingleCustomerBooking(tour).Value;
        await using var seed = database.Open();
        await seed.Seed(tour, ct);
        return booking.Id;
    }

    private async Task<Result<Guid>> DraftSchedule(Guid bookingId, CancellationToken ct) =>
        await paymentSession.Send(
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
        string heldTables, Func<Task<ResultError?>> first, Func<Task<ResultError?>> overtaken, CancellationToken ct)
    {
        await using var writes = await TableInsertLock.Take(database.ConnectionString, heldTables, ct);
        var waiting = overtaken();
        await writes.WaitForWaiters(1, ct);
        var committed = await first();
        await writes.Commit(ct);
        return (committed, await waiting);
    }
}
