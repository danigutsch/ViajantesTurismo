using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Privacy;

/// <summary>Composes the data-subject request handlers over in-memory fakes with one synthetic customer.</summary>
internal sealed class SubjectRequestHarness
{
    /// <summary>Creates the harness with an empty staff directory, so the first decision counts one active member.</summary>
    public SubjectRequestHarness()
    {
        Clock = new FakeTimeProvider(SubjectRequestTestData.Now);
        Customer = EntityBuilders.BuildCustomer(null);
        Customers.Seed(Customer);
        var staffing = new StaffingReader(Staff, Clock);
        var executor = new SubjectErasureExecutor(Records, new DocumentHoldGate(Guard, Holds, Clock), Customers, Tours, History, Clock);
        Open = new OpenSubjectRequestCommandHandler(Cases, Customers, History, Clock, UnitOfWork);
        Verify = new VerifySubjectIdentityCommandHandler(Cases, History, Clock, UnitOfWork);
        Reject = new RejectSubjectRequestCommandHandler(Cases, History, Clock, UnitOfWork);
        Export = new DeliverSubjectAccessExportCommandHandler(Cases, Records, Customers, History, Clock, UnitOfWork);
        RequestErasure = new RequestSubjectErasureCommandHandler(Cases, staffing, executor, History, Clock, UnitOfWork);
        ApproveErasure = new ApproveSubjectErasureCommandHandler(Cases, staffing, executor, History, Clock, UnitOfWork);
    }

    /// <summary>Gets the synthetic subject.</summary>
    public Customer Customer
    {
        get;
    }

    /// <summary>Gets the customer store.</summary>
    public FakeCustomerStore Customers { get; } = new();

    /// <summary>Gets the tour store.</summary>
    public FakeTourStore Tours { get; } = new();

    /// <summary>Gets the case store.</summary>
    public InMemorySubjectRequestCaseStore Cases { get; } = new();

    /// <summary>Gets the subject record store.</summary>
    public InMemorySubjectRecordStore Records { get; } = new();

    /// <summary>Gets the staff directory.</summary>
    public InMemoryStaffDirectoryStore Staff { get; } = new();

    /// <summary>Gets the disposition hold store.</summary>
    public InMemoryDispositionHoldStore Holds { get; } = new();

    /// <summary>Gets the disposition hold guard.</summary>
    public FakeDispositionHoldGuard Guard { get; } = new();

    /// <summary>Gets the disposition history.</summary>
    public FakeDocumentDispositionHistoryStore History { get; } = new();

    /// <summary>Gets the unit of work fake.</summary>
    public FakeUnitOfWork UnitOfWork { get; } = new();

    /// <summary>Gets the fixed clock.</summary>
    public FakeTimeProvider Clock
    {
        get;
    }

    /// <summary>Gets the open handler.</summary>
    public OpenSubjectRequestCommandHandler Open
    {
        get;
    }

    /// <summary>Gets the identity verification handler.</summary>
    public VerifySubjectIdentityCommandHandler Verify
    {
        get;
    }

    /// <summary>Gets the rejection handler.</summary>
    public RejectSubjectRequestCommandHandler Reject
    {
        get;
    }

    /// <summary>Gets the access export handler.</summary>
    public DeliverSubjectAccessExportCommandHandler Export
    {
        get;
    }

    /// <summary>Gets the erasure request handler.</summary>
    public RequestSubjectErasureCommandHandler RequestErasure
    {
        get;
    }

    /// <summary>Gets the erasure approval handler.</summary>
    public ApproveSubjectErasureCommandHandler ApproveErasure
    {
        get;
    }

    /// <summary>A harness holding an opened, identity-verified case of the given kind.</summary>
    public static async Task<(SubjectRequestHarness Harness, Guid CaseId)> WithVerifiedCase(string kind, CancellationToken ct)
    {
        var harness = new SubjectRequestHarness();
        return (harness, await SubjectRequestHandlerTestData.VerifiedCase(harness, kind, ct));
    }

    /// <summary>A harness whose customer has a confirmed booking with notes, holding an opened, identity-verified erasure case.</summary>
    public static async Task<(SubjectRequestHarness Harness, Guid CaseId)> WithConfirmedBookingErasureCase(CancellationToken ct)
    {
        var harness = new SubjectRequestHarness();
        harness.Records.Link(harness.Customer.Id, SubjectRequestTestData.Booking(Admin.Domain.Tours.BookingStatus.Confirmed, hasNotes: true));
        return (harness, await SubjectRequestHandlerTestData.VerifiedCase(harness, "Erasure", ct));
    }

    /// <summary>A harness whose customer is already anonymized, holding an opened, identity-verified erasure case.</summary>
    public static async Task<(SubjectRequestHarness Harness, Guid CaseId)> WithAnonymizedCustomerErasureCase(CancellationToken ct)
    {
        var harness = new SubjectRequestHarness();
        if (harness.Customer.Anonymize(SubjectRequestTestData.Now).IsFailure)
        {
            throw new InvalidOperationException("The synthetic customer could not be anonymized.");
        }

        return (harness, await SubjectRequestHandlerTestData.VerifiedCase(harness, "Erasure", ct));
    }

    /// <summary>Registers a second active staff member, so erasures need a different approver.</summary>
    public void AddSecondStaffMember()
    {
        Staff.Add(StaffMember.RegisterInitial(SubjectRequestTestData.AdminId, "Ana", Clock.GetUtcNow()).Value);
        Staff.Add(StaffMember.Register(
            Guid.CreateVersion7(), SubjectRequestTestData.SecondId, "Bruno", StaffRole.Admin, SubjectRequestTestData.AdminId, Clock.GetUtcNow(),
            ActiveStaff.Of([SubjectRequestTestData.AdminId])).Value);
    }
}
