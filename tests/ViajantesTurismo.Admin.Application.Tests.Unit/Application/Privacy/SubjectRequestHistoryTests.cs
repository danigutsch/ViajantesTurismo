using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Privacy;

public sealed class SubjectRequestHistoryTests
{
    private const string AdminId = SubjectRequestTestData.AdminId;
    private const string SecondId = SubjectRequestTestData.SecondId;

    [Fact]
    public async Task Opening_and_verifying_a_case_records_each_step_with_the_case_the_subject_and_no_reference()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;

        // Act
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Erasure", ct);

        // Assert
        var entries = harness.History.Entries;
        entries.Select(entry => entry.Kind).ShouldBe(
            [DocumentDispositionKind.SubjectRequestOpened, DocumentDispositionKind.SubjectIdentityVerified]);
        foreach (var entry in entries)
        {
            (entry.TargetId, entry.SubjectCustomerId, entry.SubjectRequestKind, entry.ActorId, entry.OccurredAt)
                .ShouldBe((caseId, harness.Customer.Id, "Erasure", AdminId, SubjectRequestTestData.Now));
            entry.ReasonCode.ShouldBeNull();
            entry.AuthorityReference.ShouldBeNull();
            entry.PurposeCode.ShouldBeNull();
            entry.DocumentLineageId.ShouldBeNull();
        }

        entries[1].VerificationMethod.ShouldBe("KnownContactChannel");
    }

    [Fact]
    public async Task Resending_an_open_request_and_a_refused_verification_record_nothing_more()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Access", ct);
        var recorded = harness.History.Entries.Count;

        // Act
        var resent = await harness.Open.Handle(
            new OpenSubjectRequestCommand(SubjectRequestHandlerTestData.CreateInput(caseId, harness.Customer.Id, "Access"), AdminId), ct);
        var verifiedAgain = await harness.Verify.Handle(
            new VerifySubjectIdentityCommand(caseId, SubjectRequestHandlerTestData.VerifyInput(), AdminId), ct);

        // Assert
        resent.IsFailure.ShouldBeTrue();
        verifiedAgain.IsFailure.ShouldBeTrue();
        harness.History.Entries.Count.ShouldBe(recorded);
    }

    [Fact]
    public async Task A_sole_admin_erasure_records_the_request_and_its_completion_with_the_staff_count()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Erasure", ct);

        // Act
        var result = await harness.RequestErasure.Handle(new RequestSubjectErasureCommand(caseId, AdminId), ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var decisions = harness.History.Entries.Where(entry => entry.TargetId == caseId).Skip(2).ToArray();
        decisions.Select(entry => (entry.Kind, entry.ActorId, entry.ActiveStaffCount, entry.ReasonCode)).ShouldBe(
        [
            (DocumentDispositionKind.SubjectErasureRequested, AdminId, 1, null),
            (DocumentDispositionKind.SubjectErasureCompleted, AdminId, 1, null),
        ]);
    }

    [Fact]
    public async Task With_two_staff_members_the_request_and_the_second_members_approval_are_recorded_by_their_own_commands()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        harness.AddSecondStaffMember();
        var ct = TestContext.Current.CancellationToken;
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Erasure", ct);

        // Act
        var requested = await harness.RequestErasure.Handle(new RequestSubjectErasureCommand(caseId, AdminId), ct);
        var afterRequest = harness.History.Entries.Select(entry => entry.Kind).ToArray();
        var ownApproval = await harness.ApproveErasure.Handle(new ApproveSubjectErasureCommand(caseId, AdminId), ct);
        var afterOwnApproval = harness.History.Entries.Count;
        var approved = await harness.ApproveErasure.Handle(new ApproveSubjectErasureCommand(caseId, SecondId), ct);

        // Assert
        requested.IsSuccess.ShouldBeTrue();
        afterRequest[^1].ShouldBe(DocumentDispositionKind.SubjectErasureRequested);
        afterRequest.ShouldNotContain(DocumentDispositionKind.SubjectErasureCompleted);
        ownApproval.IsFailure.ShouldBeTrue();
        afterOwnApproval.ShouldBe(afterRequest.Length);
        approved.IsSuccess.ShouldBeTrue();
        var completed = harness.History.Entries.Where(entry => entry.Kind == DocumentDispositionKind.SubjectErasureCompleted).ShouldHaveSingleItem();
        (completed.TargetId, completed.ActorId, completed.ActiveStaffCount).ShouldBe((caseId, SecondId, 2));
    }

    [Fact]
    public async Task A_refused_erasure_records_the_retention_exception_as_its_reason_code()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        harness.Records.Link(harness.Customer.Id, SubjectRequestTestData.Booking(BookingStatus.Confirmed, hasNotes: true));
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Erasure", ct);

        // Act
        var result = await harness.RequestErasure.Handle(new RequestSubjectErasureCommand(caseId, AdminId), ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var refused = harness.History.Entries[^1];
        (refused.Kind, refused.TargetId, refused.ReasonCode, refused.ActiveStaffCount)
            .ShouldBe((DocumentDispositionKind.SubjectErasureRefused, caseId, "ActiveBooking", 1));
    }

    [Fact]
    public async Task A_rejection_and_every_export_delivery_are_recorded()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        var accessCaseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Access", ct);
        var rejectedCaseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Erasure", ct);

        // Act
        var first = await harness.Export.Handle(new DeliverSubjectAccessExportCommand(accessCaseId, AdminId), ct);
        var second = await harness.Export.Handle(new DeliverSubjectAccessExportCommand(accessCaseId, AdminId), ct);
        var wrongKind = await harness.Export.Handle(new DeliverSubjectAccessExportCommand(rejectedCaseId, AdminId), ct);
        var rejected = await harness.Reject.Handle(
            new RejectSubjectRequestCommand(rejectedCaseId, new RejectSubjectRequestDto { ReasonCode = "reason.withdrawn" }, AdminId), ct);
        var rejectedAgain = await harness.Reject.Handle(
            new RejectSubjectRequestCommand(rejectedCaseId, new RejectSubjectRequestDto { ReasonCode = "reason.withdrawn" }, AdminId), ct);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        second.IsSuccess.ShouldBeTrue();
        wrongKind.IsFailure.ShouldBeTrue();
        rejected.IsSuccess.ShouldBeTrue();
        rejectedAgain.IsFailure.ShouldBeTrue();
        harness.History.Entries.Count(entry => entry.Kind == DocumentDispositionKind.SubjectAccessExportDelivered && entry.TargetId == accessCaseId)
            .ShouldBe(2);
        var rejection = harness.History.Entries.Where(entry => entry.Kind == DocumentDispositionKind.SubjectRequestRejected).ShouldHaveSingleItem();
        (rejection.TargetId, rejection.ReasonCode, rejection.SubjectRequestKind).ShouldBe((rejectedCaseId, "reason.withdrawn", "Erasure"));
    }

    [Fact]
    public async Task An_erasure_whose_clock_is_not_UTC_cannot_form_its_history_entry()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        harness.Records.Link(harness.Customer.Id, SubjectRequestTestData.Booking(BookingStatus.Cancelled, hasNotes: false));
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Erasure", ct);
        var subjectCase = harness.Cases.Cases.Where(candidate => candidate.Id == caseId).ShouldHaveSingleItem();
        var staffing = ActiveStaff.Of([AdminId]);
        subjectCase.RequestErasure(AdminId, SubjectRequestTestData.Now, staffing).IsSuccess.ShouldBeTrue();
        var skewedClock = new FakeTimeProvider(SubjectRequestTestData.Now.ToOffset(TimeSpan.FromHours(1)));
        var executor = new SubjectErasureExecutor(
            harness.Records, new DocumentHoldGate(harness.Guard, harness.Holds, harness.Clock), harness.Customers, harness.Tours, harness.History, skewedClock);
        Func<Task> approve = () => executor.Approve(subjectCase, AdminId, SubjectRequestTestData.Now, staffing, ct);

        // Act
        var exception = await approve.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("An erasure could not form its disposition history entry.");
    }
}
