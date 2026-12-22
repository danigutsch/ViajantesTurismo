using SharedKernel.Branding.Projection;
using SharedKernel.BuildingBlocks;
using SharedKernel.DocumentWorkflow;
using SharedKernel.Idempotency;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Application.Branding;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>
/// Wires the payment application services over in-memory stores around one EUR booking, with the clock fixed at the payment scenario instant.
/// </summary>
internal sealed class PaymentApplicationScenario
{
    /// <summary>Creates the scenario; an empty staff directory makes the first deciding actor the sole Admin.</summary>
    /// <param name="staffDirectory">A prepared staff directory, or null for an empty one.</param>
    public PaymentApplicationScenario(InMemoryStaffDirectoryStore? staffDirectory = null)
    {
        StaffDirectory = staffDirectory ?? new InMemoryStaffDirectoryStore();
        Tours.Add(Payments.Tour);
        Branding.Current = BrandingProjectionState.From(BrandingProjectionTestData.CreateEvent(revision: 1));
        Instructions = new InMemoryPaymentInstructionStore(Documents);
        Queries = new MappedDocumentQueryService(Documents);
        Idempotency = new PaymentCommandIdempotency(new IdempotentCommandRunner(IdempotencyStore, Clock), UnitOfWork);
        BookingOperations = new BookingPaymentOperations(Tours, Histories, Idempotency);
        AccountOperations = new PaymentAccountOperations(Accounts, Idempotency);
        Staffing = new StaffingReader(StaffDirectory, Clock);
        Calendar = new PaymentBusinessCalendar(Clock, TimeZoneInfo.Utc);
        Workflow = new PaymentInstructionWorkflow(
            Sender, Idempotency, Instructions, Accounts, Documents, Queries, Tours, UnitOfWork, Clock, Staffing, DispositionHistory);
        Sender.Workflow = Workflow;
    }

    /// <summary>Gets the tour and booking whose finances are exercised.</summary>
    public PaymentScenario Payments { get; } = new();

    /// <summary>Gets the controllable clock.</summary>
    public FakeTimeProvider Clock { get; } = new(PaymentScenario.Now);

    /// <summary>Gets the unit of work that counts saves.</summary>
    public FakeUnitOfWork UnitOfWork { get; } = new();

    /// <summary>Gets the idempotency store shared by every command.</summary>
    public KeyedIdempotencyStore IdempotencyStore { get; } = new();

    /// <summary>Gets the tour store holding the scenario tour.</summary>
    public FakeTourStore Tours { get; } = new();

    /// <summary>Gets the store recording staged booking histories.</summary>
    public RecordingPaymentHistoryStore Histories { get; } = new();

    /// <summary>Gets the payment account store.</summary>
    public InMemoryPaymentAccountStore Accounts { get; } = new();

    /// <summary>Gets the document store holding the instructions.</summary>
    public FakeDocumentStore Documents { get; } = new();

    /// <summary>Gets the instruction snapshot and audit store.</summary>
    public InMemoryPaymentInstructionStore Instructions
    {
        get;
    }

    /// <summary>Gets the document read projection.</summary>
    public MappedDocumentQueryService Queries
    {
        get;
    }

    /// <summary>Gets the branding projection, ready with one revision.</summary>
    public FakeBrandingProjectionStore Branding { get; } = new();

    /// <summary>Gets the staff directory read at decision time.</summary>
    public InMemoryStaffDirectoryStore StaffDirectory
    {
        get;
    }

    /// <summary>Gets the disposition history written by finalization and voiding.</summary>
    public FakeDocumentDispositionHistoryStore DispositionHistory { get; } = new();

    /// <summary>Gets the sender that routes instruction commands to their handlers.</summary>
    public PaymentInstructionSender Sender { get; } = new();

    /// <summary>Gets the idempotent payment command executor.</summary>
    public PaymentCommandIdempotency Idempotency
    {
        get;
    }

    /// <summary>Gets the booking financial operation executor.</summary>
    public BookingPaymentOperations BookingOperations
    {
        get;
    }

    /// <summary>Gets the payment account operation executor.</summary>
    public PaymentAccountOperations AccountOperations
    {
        get;
    }

    /// <summary>Gets the staffing reader over the staff directory.</summary>
    public StaffingReader Staffing
    {
        get;
    }

    /// <summary>Gets the UTC payment business calendar.</summary>
    public PaymentBusinessCalendar Calendar
    {
        get;
    }

    /// <summary>Gets the instruction workflow under test.</summary>
    public PaymentInstructionWorkflow Workflow
    {
        get;
    }

    /// <summary>Gets the booking identifier.</summary>
    public Guid BookingId => Payments.Booking.Id;

    /// <summary>Gets the current version of the booking's financial history.</summary>
    public long HistoryVersion => Payments.History.Version;

    /// <summary>A scenario holding an account that still awaits verification.</summary>
    public static (PaymentApplicationScenario Scenario, PaymentAccount Account) WithDraftAccount()
    {
        var scenario = new PaymentApplicationScenario();
        return (scenario, scenario.AddDraftAccount());
    }

    /// <summary>A scenario holding a verified EUR account.</summary>
    public static (PaymentApplicationScenario Scenario, PaymentAccount Account) WithVerifiedAccount()
    {
        var scenario = new PaymentApplicationScenario();
        return (scenario, scenario.AddVerifiedAccount());
    }

    /// <summary>A verified EUR account and an approved 100 EUR schedule, with no instruction generated yet.</summary>
    public static (PaymentApplicationScenario Scenario, PaymentAccount Account, PaymentInstallment Installment) ReadyToGenerate()
    {
        var (scenario, account) = WithVerifiedAccount();
        return (scenario, account, scenario.Payments.ApproveSchedule());
    }

    /// <summary>An approved 100 EUR schedule with one receipt recorded against its installment.</summary>
    public static (PaymentApplicationScenario Scenario, Guid ReceiptId) WithReceipt(decimal gross, decimal fees)
    {
        var scenario = new PaymentApplicationScenario();
        return (scenario, scenario.Payments.RecordReceipt(gross, fees, scenario.Payments.ApproveSchedule()));
    }

    /// <summary>A first instruction revision that <c>owner</c> generated and nobody has approved.</summary>
    public static async Task<(PaymentApplicationScenario Scenario, Guid DocumentId)> WithDraftInstruction(CancellationToken ct)
    {
        var scenario = new PaymentApplicationScenario();
        return (scenario, await scenario.GenerateEuroInstruction(ct));
    }

    /// <summary>An instruction that <c>owner</c> generated and approved.</summary>
    public static async Task<(PaymentApplicationScenario Scenario, Guid DocumentId)> WithApprovedInstruction(CancellationToken ct)
    {
        var (scenario, documentId) = await WithDraftInstruction(ct);
        await scenario.Approve(documentId, "owner", ct);
        return (scenario, documentId);
    }

    /// <summary>An instruction that <c>owner</c> generated, approved and finalized.</summary>
    public static async Task<(PaymentApplicationScenario Scenario, Guid DocumentId)> WithFinalizedInstruction(CancellationToken ct)
    {
        var (scenario, documentId) = await WithDraftInstruction(ct);
        await scenario.ApproveAndFinalize(documentId, ct);
        return (scenario, documentId);
    }

    /// <summary>Creates the generation handler over the scenario stores.</summary>
    public GeneratePaymentInstructionsCommandHandler GenerateHandler() =>
        new(Idempotency, Tours, Accounts, Documents, Instructions, new DocumentBrandingSource(Branding), Clock);

    /// <summary>Stores an account created by <c>owner</c> that still awaits verification.</summary>
    public PaymentAccount AddDraftAccount()
    {
        var account = StaffingAwareReviewTestData.DraftAccount();
        Accounts.Add(account);
        return account;
    }

    /// <summary>Stores a EUR IBAN account verified by <c>owner</c> as the sole Admin.</summary>
    public PaymentAccount AddVerifiedAccount()
    {
        var account = AddDraftAccount();
        Require(StaffingAwareReviewTestData.Verify(account, "owner", TestStaffing.SoleAdmin).IsSuccess, "The account could not be verified.");
        return account;
    }

    /// <summary>Stores a BRL Pix account verified by <c>owner</c> as the sole Admin.</summary>
    public PaymentAccount AddVerifiedPixAccount() =>
        AddVerified("Pix", PaymentRecipientDetails.CreatePix("Recipient", PixKeyType.Email, "payment@example.com").Value);

    /// <summary>Stores a BRL bank account, with or without a branch, verified by <c>owner</c> as the sole Admin.</summary>
    public PaymentAccount AddVerifiedBrazilianBankAccount(string? branch) =>
        AddVerified("Bank", PaymentRecipientDetails.CreateBrazilian("Recipient", "12345678", branch, "123456", BrazilianAccountType.Checking, "11122233396").Value);

    /// <summary>Stores a USD account at a US bank, with or without a wire routing number and BIC, verified by <c>owner</c> as the sole Admin.</summary>
    public PaymentAccount AddVerifiedUsBankAccount(string? wireRoutingNumber, string? bic) =>
        AddVerified("US bank", PaymentRecipientDetails.CreateUsBank("Recipient", UsBankAccountData.Account with
        {
            WireRoutingNumber = wireRoutingNumber,
            Bic = bic
        }).Value);

    /// <summary>Drafts and approves an FX quote of 5 BRL, or 5 of another currency, per EUR that expires at the given instant.</summary>
    public Guid ApproveQuote(DateTimeOffset expiresAt, Currency? settlementCurrency = null)
    {
        var terms = AgreedFxQuote.Create(settlementCurrency ?? Currency.Brl, 5m, "bank", "quote-1", PaymentScenario.Now, expiresAt, PaymentScenario.Now).Value;
        var quote = Payments.Tour.DraftBookingPaymentQuote(BookingId, HistoryVersion, terms, false, "owner", PaymentScenario.Now).Value;
        var approval = FinancialApproval.Create("owner", PaymentScenario.Now, FinancialReason.QuoteAgreed, true).Value;
        Require(Payments.Tour.ApproveBookingPaymentQuote(BookingId, HistoryVersion, quote, approval, TestStaffing.SoleAdmin).IsSuccess, "The quote could not be approved.");
        return quote;
    }

    /// <summary>Builds a generation request against the current history and account versions.</summary>
    public GeneratePaymentInstructionsDto GenerateInput(PaymentAccount account, IReadOnlyList<Guid> installmentIds, Guid? quoteId = null, long? expectedDocumentVersion = null) => new()
    {
        ExpectedDocumentVersion = expectedDocumentVersion,
        ExpectedVersion = HistoryVersion,
        AccountId = account.Id,
        ExpectedAccountVersion = account.Version,
        QuoteId = quoteId,
        InstallmentIds = installmentIds
    };

    /// <summary>Builds the command by which <c>owner</c> regenerates the revision from the current history, account and document versions.</summary>
    public GeneratePaymentInstructionsCommand RegenerateCommand(PaymentAccount account, PaymentInstallment installment, Guid replaces) =>
        new(BookingId, replaces, GenerateInput(account, [installment.Id], quoteId: null, DocumentVersion(replaces)), "owner", PaymentApplicationInputs.Key());

    /// <summary>Builds the command by which <c>owner</c> asks for the first instruction revision of the installment.</summary>
    public GeneratePaymentInstructionsCommand FirstGenerationCommand(PaymentAccount account, PaymentInstallment installment) =>
        new(BookingId, null, GenerateInput(account, [installment.Id]), "owner", PaymentApplicationInputs.Key());

    /// <summary>Generates the first instruction revision for the installment as <c>owner</c> and returns its document identifier.</summary>
    public async Task<Guid> GenerateInstruction(PaymentAccount account, PaymentInstallment installment, Guid? quoteId, CancellationToken ct)
    {
        var command = new GeneratePaymentInstructionsCommand(BookingId, null, GenerateInput(account, [installment.Id], quoteId), "owner", PaymentApplicationInputs.Key());
        var generated = await GenerateHandler().Handle(command, ct);
        Require(generated.IsSuccess, "The instruction could not be generated.");
        return generated.Value;
    }

    /// <summary>Approves a 100 EUR schedule, verifies a EUR account and generates the first instruction revision as <c>owner</c>.</summary>
    public async Task<Guid> GenerateEuroInstruction(CancellationToken ct) =>
        await GenerateInstruction(AddVerifiedAccount(), Payments.ApproveSchedule(), quoteId: null, ct);

    /// <summary>Gets the document version a caller must present to change the instruction.</summary>
    public long DocumentVersion(Guid documentId) => Document(documentId).Version;

    /// <summary>Gets the instruction revision.</summary>
    public DocumentRevision Revision(Guid documentId) =>
        Document(documentId).Lineage.GetRevision(documentId) ?? throw new InvalidOperationException("The instruction revision does not exist.");

    /// <summary>Captures the lifecycle status of the instruction revision and the saves counted so far.</summary>
    public PaymentInstructionLifecycleBaseline LifecycleBaseline(Guid documentId) =>
        new(Revision(documentId).Status, UnitOfWork.SaveEntitiesCallCount);

    /// <summary>Gets the document owning the instruction revision.</summary>
    public TravelDocument Document(Guid documentId) =>
        Documents.AddedDocuments.SingleOrDefault(document => document.Lineage.GetRevision(documentId) is not null) ?? throw new InvalidOperationException("The instruction document does not exist.");

    /// <summary>Gets the stored snapshot of the instruction revision.</summary>
    public async Task<PaymentInstructionSnapshot> Snapshot(Guid documentId, CancellationToken ct) =>
        await Instructions.GetSnapshot(documentId, ct) ?? throw new InvalidOperationException("The instruction snapshot does not exist.");

    /// <summary>Gets the lock target the mediator would resolve for the instruction revision.</summary>
    public async Task<PaymentInstructionTarget> Target(Guid documentId, CancellationToken ct)
    {
        var snapshot = await Snapshot(documentId, ct);
        return new PaymentInstructionTarget(documentId, snapshot.Terms.BookingId, snapshot.Terms.AccountId, snapshot.Revision);
    }

    /// <summary>Builds a confirmed lifecycle change against the instruction's current version.</summary>
    public UpdatePaymentInstructionsDto Change(Guid documentId, FinancialReasonDto reason) =>
        PaymentApplicationInputs.Change(DocumentVersion(documentId), reason);

    /// <summary>Approves the instruction as the given actor.</summary>
    public async Task Approve(Guid documentId, string actorId, CancellationToken ct)
    {
        var approved = await Workflow.Change(documentId, Change(documentId, FinancialReasonDto.InstructionApproved), actorId,
            PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Approved, ct);
        Require(approved.IsSuccess, "The instruction could not be approved.");
    }

    /// <summary>Approves and finalizes the instruction as <c>owner</c>.</summary>
    public async Task ApproveAndFinalize(Guid documentId, CancellationToken ct)
    {
        await Approve(documentId, "owner", ct);
        var finalized = await Workflow.Change(documentId, Change(documentId, FinancialReasonDto.InstructionFinalized), "owner",
            PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Finalized, ct);
        Require(finalized.IsSuccess, "The instruction could not be finalized.");
    }

    /// <summary>Retires the account as <c>owner</c>, which makes its instructions ineligible for delivery.</summary>
    public static void Retire(PaymentAccount account) =>
        Require(account.Retire(account.Version, "owner", PaymentScenario.Now, PaymentAccountReason.NoLongerUsed, true).IsSuccess, "The account could not be retired.");

    private PaymentAccount AddVerified(string label, PaymentRecipientDetails recipient)
    {
        var account = PaymentAccount.Create(Guid.CreateVersion7(), label, recipient, "owner", PaymentScenario.Now).Value;
        Require(StaffingAwareReviewTestData.Verify(account, "owner", TestStaffing.SoleAdmin).IsSuccess, "The account could not be verified.");
        Accounts.Add(account);
        return account;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
