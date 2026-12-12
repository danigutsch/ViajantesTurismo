using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Privacy;

public sealed class SubjectRequestCaseTests
{
    private const string AdminId = "admin-0001";
    private const string SecondId = "staff-0002";
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 10, 0, 0, TimeSpan.Zero);
    private static readonly ActiveStaff SoleAdmin = ActiveStaff.Of([AdminId]);
    private static readonly ActiveStaff TwoMembers = ActiveStaff.Of([AdminId, SecondId]);

    [Fact]
    public void Opening_a_case_awaits_identity_verification_and_is_audited_without_the_case_reference()
    {
        // Arrange
        var id = Guid.CreateVersion7();
        var subject = Guid.CreateVersion7();

        // Act
        var result = SubjectRequestCase.Open(id, SubjectRequestKind.Erasure, subject, "case:2026-0001", Now.AddDays(-1), AdminId, Now);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var subjectCase = result.Value;
        subjectCase.Status.ShouldBe(SubjectRequestStatus.AwaitingVerification);
        subjectCase.SubjectCustomerId.ShouldBe(subject);
        var change = subjectCase.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<SubjectRequestChangedDomainEvent>();
        change.Action.ShouldBe(SubjectRequestAction.Opened);
        change.CaseId.ShouldBe(id);
        change.ActorId.ShouldBe(AdminId);
        change.ToString().ShouldNotContain("case:2026-0001", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("has space")]
    [InlineData("name@example.test")]
    public void Opening_rejects_a_case_reference_that_is_not_an_opaque_code_without_echoing_it(string reference)
    {
        // Act
        var result = SubjectRequestCase.Open(Guid.CreateVersion7(), SubjectRequestKind.Access, Guid.CreateVersion7(), reference, Now, AdminId, Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ToString().ShouldNotContain(reference, StringComparison.Ordinal);
    }

    [Fact]
    public void Opening_rejects_an_empty_subject_an_undefined_kind_and_a_future_receipt()
    {
        // Act
        var emptySubject = SubjectRequestCase.Open(Guid.CreateVersion7(), SubjectRequestKind.Access, Guid.Empty, "case-1", Now, AdminId, Now);
        var undefinedKind = SubjectRequestCase.Open(Guid.CreateVersion7(), (SubjectRequestKind)99, Guid.CreateVersion7(), "case-1", Now, AdminId, Now);
        var futureReceipt = SubjectRequestCase.Open(Guid.CreateVersion7(), SubjectRequestKind.Access, Guid.CreateVersion7(), "case-1", Now.AddMinutes(1), AdminId, Now);

        // Assert
        emptySubject.Status.ShouldBe(ResultStatus.Invalid);
        undefinedKind.Status.ShouldBe(ResultStatus.Invalid);
        futureReceipt.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void Identity_verification_records_the_method_and_actor_and_keeps_only_an_opaque_evidence_reference()
    {
        // Arrange
        var subjectCase = SubjectRequestTestData.Opened(SubjectRequestKind.Access);

        // Act
        var result = subjectCase.VerifyIdentity(IdentityVerificationMethod.IdentityDocumentSighted, "evidence:rs-42", AdminId, Now);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        subjectCase.Status.ShouldBe(SubjectRequestStatus.Verified);
        subjectCase.VerificationMethod.ShouldBe(IdentityVerificationMethod.IdentityDocumentSighted);
        subjectCase.VerifiedBy.ShouldBe(AdminId);
        var change = subjectCase.GetDomainEvents().OfType<SubjectRequestChangedDomainEvent>().Last();
        change.Action.ShouldBe(SubjectRequestAction.IdentityVerified);
        change.VerificationMethod.ShouldBe(IdentityVerificationMethod.IdentityDocumentSighted);
        change.ToString().ShouldNotContain("evidence:rs-42", StringComparison.Ordinal);
    }

    [Fact]
    public void Identity_verification_rejects_free_text_evidence_and_a_second_verification()
    {
        // Arrange
        var subjectCase = SubjectRequestTestData.Opened(SubjectRequestKind.Access);

        // Act
        var freeText = subjectCase.VerifyIdentity(IdentityVerificationMethod.KnownContactChannel, "passport 123 seen", AdminId, Now);
        var verified = subjectCase.VerifyIdentity(IdentityVerificationMethod.KnownContactChannel, "evidence-1", AdminId, Now);
        var again = subjectCase.VerifyIdentity(IdentityVerificationMethod.KnownContactChannel, "evidence-2", AdminId, Now);

        // Assert
        freeText.Status.ShouldBe(ResultStatus.Invalid);
        verified.IsSuccess.ShouldBeTrue();
        again.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public void An_unverified_case_cannot_be_exported_or_erased()
    {
        // Arrange
        var access = SubjectRequestTestData.Opened(SubjectRequestKind.Access);
        var erasure = SubjectRequestTestData.Opened(SubjectRequestKind.Erasure);

        // Act
        var export = access.RecordAccessExport(AdminId, Now);
        var erase = erasure.RequestErasure(AdminId, Now, SoleAdmin);

        // Assert
        export.Status.ShouldBe(ResultStatus.Conflict);
        erase.Status.ShouldBe(ResultStatus.Conflict);
        access.Status.ShouldBe(SubjectRequestStatus.AwaitingVerification);
        erasure.Status.ShouldBe(SubjectRequestStatus.AwaitingVerification);
    }

    [Fact]
    public void A_verified_access_case_completes_on_export_and_each_delivery_is_audited()
    {
        // Arrange
        var subjectCase = SubjectRequestTestData.Verified(SubjectRequestKind.Access);

        // Act
        var first = subjectCase.RecordAccessExport(AdminId, Now);
        var second = subjectCase.RecordAccessExport(AdminId, Now.AddMinutes(5));

        // Assert
        first.IsSuccess.ShouldBeTrue();
        second.IsSuccess.ShouldBeTrue();
        subjectCase.Status.ShouldBe(SubjectRequestStatus.Completed);
        subjectCase.ExportDeliveryCount.ShouldBe(2);
        subjectCase.GetDomainEvents().OfType<SubjectRequestChangedDomainEvent>()
            .Count(change => change.Action == SubjectRequestAction.ExportDelivered).ShouldBe(2);
    }

    [Fact]
    public void An_erasure_case_is_not_exported_and_an_access_case_is_not_erased()
    {
        // Arrange
        var access = SubjectRequestTestData.Verified(SubjectRequestKind.Access);
        var erasure = SubjectRequestTestData.Verified(SubjectRequestKind.Erasure);

        // Act
        var erase = access.RequestErasure(AdminId, Now, SoleAdmin);
        var export = erasure.RecordAccessExport(AdminId, Now);

        // Assert
        erase.Status.ShouldBe(ResultStatus.Conflict);
        export.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public void A_sole_admin_requests_and_approves_an_erasure_alone_and_the_count_of_one_is_recorded()
    {
        // Arrange
        var subjectCase = SubjectRequestTestData.Verified(SubjectRequestKind.Erasure);

        // Act
        var requested = subjectCase.RequestErasure(AdminId, Now, SoleAdmin);
        var canApprove = subjectCase.EnsureCanApproveErasure(AdminId, SoleAdmin);
        var approved = subjectCase.ApproveErasure(AdminId, Now, SoleAdmin, SubjectErasureOutcome.Erased(3, 1));

        // Assert
        requested.IsSuccess.ShouldBeTrue();
        canApprove.IsSuccess.ShouldBeTrue();
        approved.IsSuccess.ShouldBeTrue();
        subjectCase.Status.ShouldBe(SubjectRequestStatus.Completed);
        subjectCase.ErasureRequestActiveStaffCount.ShouldBe(1);
        subjectCase.ErasureApprovalActiveStaffCount.ShouldBe(1);
        subjectCase.ErasureApprovedBy.ShouldBe(AdminId);
        subjectCase.ErasedDraftRevisionCount.ShouldBe(3);
        subjectCase.RetainedFinalizedRevisionCount.ShouldBe(1);
    }

    [Fact]
    public void With_two_active_members_the_requester_cannot_approve_their_own_erasure()
    {
        // Arrange
        var subjectCase = SubjectRequestTestData.Verified(SubjectRequestKind.Erasure);
        subjectCase.RequestErasure(AdminId, Now, TwoMembers).IsSuccess.ShouldBeTrue();

        // Act
        var canApprove = subjectCase.EnsureCanApproveErasure(AdminId, TwoMembers);
        var approved = subjectCase.ApproveErasure(AdminId, Now, TwoMembers, SubjectErasureOutcome.Erased(1, 0));

        // Assert
        canApprove.Status.ShouldBe(ResultStatus.Conflict);
        approved.Status.ShouldBe(ResultStatus.Conflict);
        subjectCase.Status.ShouldBe(SubjectRequestStatus.AwaitingErasureApproval);
        subjectCase.ErasureApprovedBy.ShouldBeNull();
    }

    [Fact]
    public void With_two_active_members_a_different_active_member_approves_the_erasure()
    {
        // Arrange
        var subjectCase = SubjectRequestTestData.Verified(SubjectRequestKind.Erasure);
        subjectCase.RequestErasure(AdminId, Now, TwoMembers).IsSuccess.ShouldBeTrue();

        // Act
        var approved = subjectCase.ApproveErasure(SecondId, Now.AddMinutes(1), TwoMembers, SubjectErasureOutcome.Erased(2, 0));

        // Assert
        approved.IsSuccess.ShouldBeTrue();
        subjectCase.Status.ShouldBe(SubjectRequestStatus.Completed);
        subjectCase.ErasureRequestedBy.ShouldBe(AdminId);
        subjectCase.ErasureApprovedBy.ShouldBe(SecondId);
        subjectCase.ErasureApprovalActiveStaffCount.ShouldBe(2);
    }

    [Fact]
    public void A_deactivated_member_cannot_approve_an_erasure()
    {
        // Arrange
        var subjectCase = SubjectRequestTestData.Verified(SubjectRequestKind.Erasure);
        subjectCase.RequestErasure(AdminId, Now, TwoMembers).IsSuccess.ShouldBeTrue();
        var afterDeactivation = ActiveStaff.Of([AdminId, "staff-0003"]);

        // Act
        var approved = subjectCase.ApproveErasure(SecondId, Now, afterDeactivation, SubjectErasureOutcome.Erased(1, 0));

        // Assert
        approved.Status.ShouldBe(ResultStatus.Conflict);
        subjectCase.Status.ShouldBe(SubjectRequestStatus.AwaitingErasureApproval);
    }

    [Fact]
    public void An_approved_erasure_refused_by_a_hold_closes_the_case_as_refused_with_the_reason()
    {
        // Arrange
        var subjectCase = SubjectRequestTestData.Verified(SubjectRequestKind.Erasure);
        subjectCase.RequestErasure(AdminId, Now, SoleAdmin).IsSuccess.ShouldBeTrue();

        // Act
        var result = subjectCase.ApproveErasure(AdminId, Now, SoleAdmin, SubjectErasureOutcome.Refused(SubjectRequestRefusalReason.DispositionHold));

        // Assert
        result.IsSuccess.ShouldBeTrue();
        subjectCase.Status.ShouldBe(SubjectRequestStatus.Refused);
        subjectCase.RefusalReason.ShouldBe(SubjectRequestRefusalReason.DispositionHold);
        subjectCase.ErasedDraftRevisionCount.ShouldBeNull();
        var change = subjectCase.GetDomainEvents().OfType<SubjectRequestChangedDomainEvent>().Last();
        change.Action.ShouldBe(SubjectRequestAction.ErasureRefused);
        change.RefusalReason.ShouldBe(SubjectRequestRefusalReason.DispositionHold);
    }

    [Fact]
    public void A_case_can_be_rejected_until_it_is_closed_and_a_closed_case_stays_closed()
    {
        // Arrange
        var subjectCase = SubjectRequestTestData.Opened(SubjectRequestKind.Erasure);

        // Act
        var rejected = subjectCase.Reject("identity-not-confirmed", AdminId, Now);
        var verifyAfter = subjectCase.VerifyIdentity(IdentityVerificationMethod.KnownContactChannel, "evidence-1", AdminId, Now);
        var rejectAgain = subjectCase.Reject("other", AdminId, Now);

        // Assert
        rejected.IsSuccess.ShouldBeTrue();
        subjectCase.Status.ShouldBe(SubjectRequestStatus.Rejected);
        subjectCase.RejectionReasonCode.ShouldBe("identity-not-confirmed");
        verifyAfter.Status.ShouldBe(ResultStatus.Conflict);
        rejectAgain.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public void Every_change_raises_one_audit_event_until_the_events_are_cleared()
    {
        // Arrange
        var subjectCase = SubjectRequestTestData.Verified(SubjectRequestKind.Access);

        // Act
        var raised = subjectCase.GetDomainEvents().Count;
        subjectCase.ClearDomainEvents();

        // Assert
        raised.ShouldBe(2);
        subjectCase.GetDomainEvents().ShouldBeEmpty();
    }

    [Fact]
    public void A_completed_customer_erasure_records_the_anonymization_erased_notes_and_restricted_financial_records()
    {
        // Arrange
        var subjectCase = SubjectRequestTestData.Verified(SubjectRequestKind.Erasure);
        subjectCase.RequestErasure(AdminId, Now, SoleAdmin).IsSuccess.ShouldBeTrue();
        var outcome = SubjectErasureOutcome.Erased(2, 1, customerAnonymized: true, erasedBookingNotes: 3, restrictedFinancialRecords: 4);

        // Act
        var result = subjectCase.ApproveErasure(AdminId, Now, SoleAdmin, outcome);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        subjectCase.CustomerAnonymized.ShouldBe(true);
        subjectCase.ErasedBookingNoteCount.ShouldBe(3);
        subjectCase.RestrictedFinancialRecordCount.ShouldBe(4);
        var change = subjectCase.GetDomainEvents().OfType<SubjectRequestChangedDomainEvent>().Last();
        change.ErasedRecordCount.ShouldBe(6);
        change.RetainedRecordCount.ShouldBe(5);
    }
}
