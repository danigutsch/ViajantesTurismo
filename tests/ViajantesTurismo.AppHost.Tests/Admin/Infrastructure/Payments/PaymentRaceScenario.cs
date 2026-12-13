using SharedKernel.BuildingBlocks;
using SharedKernel.Idempotency;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>Runs two payment commands through the real mediator, transaction and stores on PostgreSQL, both past their reads before either writes.</summary>
internal sealed class PaymentRaceScenario : IAsyncDisposable
{
    private const string Operations = "messaging.idempotency_keys";
    private const string Accounts = "\"PaymentAccounts\"";
    private const string Tours = "\"Tours\", \"BookingPaymentHistories\"";
    private const string Documents = "\"DocumentLineages\", \"DocumentDrafts\"";
    private const string Instructions = Documents + ", \"PaymentAudits\"";

    private readonly PostgreSqlPaymentScenario database;
    private readonly PaymentInstructionDraftScenario instructions;
    private readonly PaymentTestSession first;
    private readonly PaymentTestSession second;

    private PaymentRaceScenario(PostgreSqlPaymentScenario database)
    {
        this.database = database;
        instructions = PaymentInstructionDraftScenario.Create(database.Clock.GetUtcNow(), withCompanion: false);
        first = database.Open();
        second = database.Open();
    }

    /// <summary>Stores a booking with an approved schedule and a verified recipient account.</summary>
    public static async Task<PaymentRaceScenario> Create(PostgreSqlTestServerFixture fixture, CancellationToken ct)
    {
        var database = await PostgreSqlPaymentScenario.Create(fixture, ct);
        var scenario = new PaymentRaceScenario(database);
        await scenario.instructions.Seed(scenario.first, ct);
        return scenario;
    }

    /// <summary>Sends one account creation twice at once and returns both answers with the number of stored accounts and audit rows.</summary>
    public async Task<(Result<Guid>[] Answers, int Accounts, int Audits)> CreateAccountTwice(CancellationToken ct)
    {
        var command = new CreatePaymentAccountCommand(new CreatePaymentAccountDto { Label = "EUR", Recipient = Recipient() }, "owner", IdempotencyKey.From("create-twice"));
        var before = (Accounts: await first.AccountCount(ct), Audits: await first.AuditCount(ct));
        var answers = await Race(Operations, () => first.Send(command, ct).AsTask(), () => second.Send(command, ct).AsTask(), ct);
        return (answers, await first.AccountCount(ct) - before.Accounts, await first.AuditCount(ct) - before.Audits);
    }

    /// <summary>Reviews and retires one new account at once, and returns both errors with the stored account.</summary>
    public async Task<(ResultError?[] Errors, GetPaymentAccountDto Stored)> ReviewAndRetireAccount(CancellationToken ct)
    {
        var account = PaymentAccount.Create(
            Guid.CreateVersion7(), "Raced", PaymentRecipientDetails.CreateIban("Recipient", "DE89370400440532013000", "COBADEFFXXX", Currency.Eur).Value,
            "owner", database.Clock.GetUtcNow()).Value;
        await first.SeedAccount(account, ct);
        var review = new ReviewPaymentAccountCommand(
            account.Id, new ReviewPaymentAccountDto { ExpectedVersion = account.Version, Outcome = PaymentAccountReviewOutcomeDto.Approved },
            PaymentInstructionDraftScenario.Reviewer, IdempotencyKey.From("race-review"));
        var answers = await Race(Accounts, () => first.Send(review, ct).AsTask(), () => second.Send(Retire(account.Id, account.Version), ct).AsTask(), ct);
        return (Errors(answers), (await first.Accounts.GetById(account.Id, ct)).ShouldNotBeNull());
    }

    /// <summary>Drafts two first payment schedules for a new booking at once, and returns both errors with the stored history version.</summary>
    public async Task<(ResultError?[] Errors, long? Version)> DraftTwoFirstSchedules(CancellationToken ct)
    {
        var tour = EntityBuilders.BuildTour(new TourOptions("raced-tour", "Raced tour", Pricing: new TourPricingOptions(Currency: Currency.Eur)));
        var bookingId = BookingTestHelpers.AddSingleCustomerBooking(tour).Value.Id;
        await first.Seed(tour, ct);
        var answers = await Race(Tours, () => first.Send(Draft(bookingId, "one"), ct).AsTask(), () => second.Send(Draft(bookingId, "two"), ct).AsTask(), ct);
        return (Errors(answers), (await first.Financials.GetByBookingId(bookingId, ct))?.Version);
    }

    /// <summary>Generates the first payment instructions of one booking twice at once under two operation keys, and returns both errors.</summary>
    public async Task<ResultError?[]> GenerateTwice(CancellationToken ct) => Errors(await Race(
        Instructions, () => first.Send(instructions.Generation("one"), ct).AsTask(), () => second.Send(instructions.Generation("two"), ct).AsTask(), ct));

    /// <summary>Requests changes to the instructions and approves them at once, and returns both errors.</summary>
    public async Task<ResultError?[]> RequestChangesAndApprove(CancellationToken ct)
    {
        var documentId = await instructions.Generate(first, ct);
        var version = (await first.Instructions.GetById(documentId, ct)).ShouldNotBeNull().DocumentVersion;
        return Errors(await Race(
            Instructions,
            () => first.Instructions.Review(documentId, new ReviewPaymentInstructionsDto { ExpectedDocumentVersion = version, ChangesRequested = true },
                PaymentInstructionDraftScenario.Reviewer, IdempotencyKey.From("race-changes"), ct).AsTask(),
            () => second.Instructions.Change(documentId, Change(version, FinancialReasonDto.InstructionApproved),
                PaymentInstructionDraftScenario.Owner, IdempotencyKey.From("race-approve"), PaymentInstructionAuditOperation.Approved, ct).AsTask(),
            ct));
    }

    /// <summary>Retires the recipient account while the generation of instructions for it waits to be written, and returns both errors.</summary>
    public async Task<(ResultError? Retirement, ResultError? Generation)> RetireBeforeInstructionsAreWritten(CancellationToken ct) =>
        await RetireBefore(async () => (await first.Send(instructions.Generation("retired"), ct)).ErrorDetails, ct);

    /// <summary>Retires the recipient account while the finalization of approved instructions waits to be written, and returns both errors.</summary>
    public async Task<(ResultError? Retirement, ResultError? Finalization)> RetireBeforeFinalizationIsWritten(CancellationToken ct)
    {
        var documentId = await instructions.Generate(first, ct);
        (await PaymentInstructionDraftScenario.ApproveAsOwner(first, documentId, ct)).IsSuccess.ShouldBeTrue();
        var version = (await first.Instructions.GetById(documentId, ct)).ShouldNotBeNull().DocumentVersion;
        return await RetireBefore(
            async () => (await first.Instructions.Change(documentId, Change(version, FinancialReasonDto.InstructionFinalized),
                PaymentInstructionDraftScenario.Owner, IdempotencyKey.From("race-finalize"), PaymentInstructionAuditOperation.Finalized, ct)).ErrorDetails,
            ct);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await first.DisposeAsync();
        await second.DisposeAsync();
        await database.DisposeAsync();
    }

    private static ResultError?[] Errors(IEnumerable<Result<Guid>> answers) => [.. answers.Select(static answer => answer.ErrorDetails)];

    private static UpdatePaymentInstructionsDto Change(long version, FinancialReasonDto reason) => new()
    {
        ExpectedDocumentVersion = version,
        Confirmed = true,
        Reason = reason
    };

    private static RetirePaymentAccountCommand Retire(Guid accountId, long version) => new(
        accountId, new RetirePaymentAccountDto { ExpectedVersion = version, Confirmed = true, Reason = PaymentAccountReasonDto.NoLongerUsed },
        PaymentInstructionDraftScenario.Owner, IdempotencyKey.From("race-retire"));

    private static PaymentRecipientDto Recipient() => new()
    {
        Kind = PaymentAccountKindDto.Iban,
        SettlementCurrency = "EUR",
        RecipientName = "Recipient",
        Iban = "DE89370400440532013000",
        Bic = "COBADEFFXXX"
    };

    private static DraftBookingPaymentScheduleCommand Draft(Guid bookingId, string key) => new(
        bookingId,
        new CreatePaymentScheduleDto
        {
            ExpectedVersion = 0,
            ObligationEuro = 100m,
            Installments = [new PaymentInstallmentDto { EuroAmount = 100m, DueDate = new DateOnly(2030, 1, 10) }]
        },
        PaymentInstructionDraftScenario.Owner,
        IdempotencyKey.From("race-draft-" + key));

    private async Task<(ResultError? Retirement, ResultError? Overtaken)> RetireBefore(Func<Task<ResultError?>> overtaken, CancellationToken ct)
    {
        await using var writes = await TableInsertLock.Take(database.ConnectionString, Documents, ct);
        var waiting = overtaken();
        await writes.WaitForWaiters(1, ct);
        var retirement = await second.Send(Retire(instructions.AccountId, instructions.AccountVersion), ct);
        await writes.Commit(ct);
        return (retirement.ErrorDetails, await waiting);
    }

    private async Task<Result<Guid>[]> Race(string heldTables, Func<Task<Result<Guid>>> one, Func<Task<Result<Guid>>> other, CancellationToken ct)
    {
        await using var writes = await TableInsertLock.Take(database.ConnectionString, heldTables, ct);
        var firstAnswer = one();
        var secondAnswer = other();
        await writes.WaitForWaiters(2, ct);
        await writes.Commit(ct);
        return await Task.WhenAll(firstAnswer, secondAnswer);
    }
}
