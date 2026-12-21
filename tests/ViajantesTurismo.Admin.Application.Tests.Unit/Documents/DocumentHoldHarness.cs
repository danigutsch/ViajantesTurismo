using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Composes the hold handlers over in-memory fakes with one known synthetic document and lineage.</summary>
internal sealed class DocumentHoldHarness
{
    /// <summary>The synthetic actor id used by default.</summary>
    public const string ActorId = "actor-0001";

    /// <summary>The synthetic id of a second active staff member.</summary>
    public const string SecondActorId = "actor-0002";

    /// <summary>The synthetic correlation id used by default.</summary>
    public const string CorrelationId = "9a3ca841b4354928861c660a6e4e1b99";

    private DocumentHoldHarness(DateTimeOffset now)
    {
        Now = now;
        Clock = new FakeTimeProvider(now);
        Store = new InMemoryDispositionHoldStore();
        Query = new FakeDocumentHoldQuery(Store);
        Query.LineageByDocument[DocumentId] = LineageId;
        UnitOfWork = new FakeUnitOfWork();
        AuditStore = new FakeDocumentAuditStore();
        History = new FakeDocumentDispositionHistoryStore();
        Query.Releases = Releases;
        StaffReader = new StaffingReader(StaffStore, Clock);
        var auditWriter = new DocumentAuditWriter(AuditStore, UnitOfWork, Clock);
        Place = new PlaceDocumentHoldCommandHandler(Query, Store, Clock, auditWriter, History);
        Release = new ReleaseDocumentHoldCommandHandler(Query, Store, Releases, StaffReader, Clock, auditWriter, History);
        ApproveRelease = new ApproveDocumentHoldReleaseCommandHandler(Query, Store, Releases, StaffReader, Clock, auditWriter, History);
        WithdrawRelease = new WithdrawDocumentHoldReleaseCommandHandler(Query, Store, Releases, Clock, auditWriter, History);
        List = new ListDocumentHoldsQueryHandler(Query, Clock);
        Get = new GetDocumentHoldQueryHandler(Query, Clock);
        Overview = new ListDocumentHoldOverviewQueryHandler(Query, Clock);
    }

    /// <summary>Gets the synthetic document revision id.</summary>
    public Guid DocumentId { get; } = Guid.CreateVersion7();

    /// <summary>Gets the synthetic lineage id of the document.</summary>
    public Guid LineageId { get; } = Guid.CreateVersion7();

    /// <summary>Gets the fixed clock time.</summary>
    public DateTimeOffset Now
    {
        get;
    }

    /// <summary>Gets the fixed clock.</summary>
    public FakeTimeProvider Clock
    {
        get;
    }

    /// <summary>Gets the in-memory hold store.</summary>
    public InMemoryDispositionHoldStore Store
    {
        get;
    }

    /// <summary>Gets the document audit store fake.</summary>
    public FakeDocumentAuditStore AuditStore
    {
        get;
    }

    /// <summary>Gets the disposition history store fake.</summary>
    public FakeDocumentDispositionHistoryStore History
    {
        get;
    }

    /// <summary>Gets the lineage and hold query fake.</summary>
    public FakeDocumentHoldQuery Query
    {
        get;
    }

    /// <summary>Gets the unit of work fake.</summary>
    public FakeUnitOfWork UnitOfWork
    {
        get;
    }

    /// <summary>Gets the place handler.</summary>
    public PlaceDocumentHoldCommandHandler Place
    {
        get;
    }

    /// <summary>Gets the release handler.</summary>
    public ReleaseDocumentHoldCommandHandler Release
    {
        get;
    }

    /// <summary>Gets the release approval handler.</summary>
    public ApproveDocumentHoldReleaseCommandHandler ApproveRelease
    {
        get;
    }

    /// <summary>Gets the release withdrawal handler.</summary>
    public WithdrawDocumentHoldReleaseCommandHandler WithdrawRelease
    {
        get;
    }

    /// <summary>Gets the in-memory release request store.</summary>
    public InMemoryDocumentHoldReleaseStore Releases { get; } = new();

    /// <summary>Gets the in-memory staff directory, empty until a decision or a test adds members.</summary>
    public InMemoryStaffDirectoryStore StaffStore { get; } = new();

    /// <summary>Gets the staffing reader the release handlers use.</summary>
    public StaffingReader StaffReader
    {
        get;
    }

    /// <summary>Gets the list handler.</summary>
    public ListDocumentHoldsQueryHandler List
    {
        get;
    }

    /// <summary>Gets the single-hold handler.</summary>
    public GetDocumentHoldQueryHandler Get
    {
        get;
    }

    /// <summary>Gets the cross-document overview handler.</summary>
    public ListDocumentHoldOverviewQueryHandler Overview
    {
        get;
    }

    /// <summary>Creates a harness at a fixed time.</summary>
    public static DocumentHoldHarness Create() => new(new DateTimeOffset(2026, 10, 31, 12, 0, 0, TimeSpan.Zero));

    /// <summary>Creates a harness whose staff directory holds the two default admins.</summary>
    public static DocumentHoldHarness WithTwoAdmins()
    {
        var harness = Create();
        harness.AddActiveStaff(ActorId, SecondActorId);
        return harness;
    }

    /// <summary>Places a hold on the synthetic document and returns its identifier; fails when the setup is refused.</summary>
    public async Task<Guid> PlaceHold(CancellationToken ct)
    {
        var placed = await Place.Handle(CreatePlaceCommand(), ct);
        return placed.IsSuccess
            ? placed.Value.Id
            : throw new InvalidOperationException($"The test hold was refused: {placed.Status}.");
    }

    /// <summary>Requests the release of a hold as the default actor; fails when the setup is refused.</summary>
    public async Task RequestRelease(Guid holdId, CancellationToken ct)
    {
        var requested = await Release.Handle(CreateReleaseCommand(holdId), ct);
        _ = requested.IsSuccess
            ? requested
            : throw new InvalidOperationException($"The test release request was refused: {requested.Status}.");
    }

    /// <summary>Creates a valid place command for the synthetic document.</summary>
    public PlaceDocumentHoldCommand CreatePlaceCommand(string purposeCode = "purpose.claim-001") => new(
        DocumentId,
        Guid.CreateVersion7(),
        SharedKernel.DispositionHold.HoldBasis.LegalClaim,
        purposeCode,
        "authority:case-0001",
        Now.AddDays(90),
        null,
        CreateAuditContext(ActorId));

    /// <summary>Creates a valid release command for a hold on the synthetic document.</summary>
    public ReleaseDocumentHoldCommand CreateReleaseCommand(Guid holdId, string actorId = ActorId) => new(
        DocumentId,
        holdId,
        Guid.CreateVersion7(),
        "reason.case-closed",
        CreateAuditContext(actorId));

    /// <summary>Creates a release approval command for a hold on the synthetic document.</summary>
    public ApproveDocumentHoldReleaseCommand CreateApproveReleaseCommand(Guid holdId, string actorId) => new(
        DocumentId,
        holdId,
        CreateAuditContext(actorId));

    /// <summary>Creates a release withdrawal command for a hold on the synthetic document.</summary>
    public WithdrawDocumentHoldReleaseCommand CreateWithdrawReleaseCommand(Guid holdId, string actorId) => new(
        DocumentId,
        holdId,
        CreateAuditContext(actorId));

    /// <summary>Registers the given subjects as active staff members.</summary>
    public void AddActiveStaff(params string[] subjectIds)
    {
        ArgumentNullException.ThrowIfNull(subjectIds);
        var initial = StaffMember.RegisterInitial(subjectIds[0], "Admin 1", Now).Value;
        StaffStore.Add(initial);
        foreach (var subject in subjectIds.Skip(1))
        {
            var current = ActiveStaff.Of(StaffStore.Members.Where(member => member.IsActive && member.Role.CanApprove()).Select(member => member.SubjectId));
            StaffStore.Add(StaffMember.Register(Guid.CreateVersion7(), subject, "Staff " + subject, StaffRole.Admin, subjectIds[0], Now, current).Value);
        }
    }

    /// <summary>Registers one more active member of the role next to the already registered staff; only an Admin counts as an approver.</summary>
    public void AddActiveMember(string subject, StaffRole role)
    {
        var current = ActiveStaff.Of(StaffStore.Members.Where(member => member.IsActive && member.Role.CanApprove()).Select(member => member.SubjectId));
        StaffStore.Add(StaffMember.Register(Guid.CreateVersion7(), subject, "Staff " + subject, role, ActorId, Now, current).Value);
    }

    /// <summary>Creates a document audit context for the given actor.</summary>
    public static DocumentAuditContext CreateAuditContext(string actorId) => DocumentAuditContext.Create(actorId, CorrelationId).Value;
}
