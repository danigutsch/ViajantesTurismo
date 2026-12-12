using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Privacy;

public sealed class SubjectRequestCaseRestoreTests
{
    private const string AdminId = SubjectRequestTestData.AdminId;
    private const string SecondId = SubjectRequestTestData.SecondId;
    private static readonly DateTimeOffset Now = SubjectRequestTestData.Now;
    private static readonly ActiveStaff SoleAdmin = ActiveStaff.Of([AdminId]);
    private static readonly ActiveStaff TwoMembers = ActiveStaff.Of([AdminId, SecondId]);

    [Fact]
    public void Each_change_is_handed_out_once_with_the_case_the_subject_and_its_detail_and_without_the_references()
    {
        // Arrange
        var subjectCase = SubjectRequestTestData.Verified(SubjectRequestKind.Erasure);
        subjectCase.RequestErasure(AdminId, Now.AddMinutes(1), TwoMembers).IsSuccess.ShouldBeTrue();
        subjectCase.ApproveErasure(SecondId, Now.AddMinutes(2), TwoMembers, SubjectErasureOutcome.Refused(SubjectRequestRefusalReason.DispositionHold))
            .IsSuccess.ShouldBeTrue();

        // Act
        var changes = subjectCase.TakeUnrecordedChanges();
        var again = subjectCase.TakeUnrecordedChanges();

        // Assert
        changes.Select(change => (change.Action, change.ActorId, change.OccurredAt)).ShouldBe(
        [
            (SubjectRequestAction.Opened, AdminId, Now),
            (SubjectRequestAction.IdentityVerified, AdminId, Now),
            (SubjectRequestAction.ErasureRequested, AdminId, Now.AddMinutes(1)),
            (SubjectRequestAction.ErasureRefused, SecondId, Now.AddMinutes(2)),
        ]);
        foreach (var change in changes)
        {
            (change.CaseId, change.SubjectCustomerId, change.Kind)
                .ShouldBe((subjectCase.Id, subjectCase.SubjectCustomerId, SubjectRequestKind.Erasure));
            change.ToString().ShouldNotContain("case-1", StringComparison.Ordinal);
            change.ToString().ShouldNotContain("evidence-1", StringComparison.Ordinal);
        }

        changes[1].VerificationMethod.ShouldBe(IdentityVerificationMethod.KnownContactChannel);
        changes[2].ActiveStaffCount.ShouldBe(2);
        (changes[3].ActiveStaffCount, changes[3].RefusalReason).ShouldBe((2, SubjectRequestRefusalReason.DispositionHold));
        again.ShouldBeEmpty();
    }

    [Fact]
    public void A_rejection_is_handed_out_with_its_reason_code()
    {
        // Arrange
        var subjectCase = SubjectRequestTestData.Opened(SubjectRequestKind.Access);
        _ = subjectCase.TakeUnrecordedChanges();
        subjectCase.Reject("reason.unverified", AdminId, Now.AddMinutes(1)).IsSuccess.ShouldBeTrue();

        // Act
        var change = subjectCase.TakeUnrecordedChanges().ShouldHaveSingleItem();

        // Assert
        (change.Action, change.RejectionReasonCode, change.RefusalReason).ShouldBe((SubjectRequestAction.Rejected, "reason.unverified", null));
    }

    [Fact]
    public void A_recorded_opening_opens_the_case_with_a_placeholder_reference_and_audits_nothing()
    {
        // Arrange
        var opening = SubjectRequestRecordedChangeTestData.Opening(SubjectRequestKind.Erasure);

        // Act
        var result = SubjectRequestCase.RestoreOpened(opening);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var subjectCase = result.Value;
        (subjectCase.Id, subjectCase.SubjectCustomerId, subjectCase.Kind, subjectCase.Status)
            .ShouldBe((opening.CaseId, opening.SubjectCustomerId, SubjectRequestKind.Erasure, SubjectRequestStatus.AwaitingVerification));
        (subjectCase.OpenedBy, subjectCase.OpenedAt, subjectCase.ReceivedAt).ShouldBe((AdminId, Now, Now));
        subjectCase.CaseReference.ShouldBe($"restored:{opening.CaseId:N}");
        SubjectRequestCase.IsOpaqueCode(subjectCase.CaseReference).ShouldBeTrue();
        subjectCase.GetDomainEvents().ShouldBeEmpty();
        subjectCase.TakeUnrecordedChanges().ShouldBeEmpty();
    }

    [Fact]
    public void A_recorded_opening_that_names_no_case_no_subject_no_actor_or_another_action_opens_nothing()
    {
        // Arrange
        var opening = SubjectRequestRecordedChangeTestData.Opening(SubjectRequestKind.Access);

        // Act
        Result<SubjectRequestCase>[] results =
        [
            SubjectRequestCase.RestoreOpened(opening with { Action = SubjectRequestAction.IdentityVerified }),
            SubjectRequestCase.RestoreOpened(opening with { CaseId = Guid.Empty }),
            SubjectRequestCase.RestoreOpened(opening with { SubjectCustomerId = Guid.Empty }),
            SubjectRequestCase.RestoreOpened(opening with { Kind = (SubjectRequestKind)99 }),
            SubjectRequestCase.RestoreOpened(opening with { ActorId = " " }),
            SubjectRequestCase.RestoreOpened(opening with { OccurredAt = Now.ToOffset(TimeSpan.FromHours(1)) }),
        ];

        // Assert
        foreach (var result in results)
        {
            result.Status.ShouldBe(ResultStatus.Invalid);
        }
    }

    [Fact]
    public void A_recorded_erasure_is_restored_step_by_step_with_the_recorded_actors_times_and_staff_counts()
    {
        // Arrange
        var subjectCase = SubjectRequestRecordedChangeTestData.RestoredAwaitingApproval(activeStaffCount: 2);
        var decision = SubjectRequestRecordedChangeTestData.For(subjectCase, SubjectRequestAction.ErasureCompleted, Now.AddMinutes(3)) with
        {
            ActorId = SecondId,
            ActiveStaffCount = 2,
        };

        // Act
        var pendingStatus = subjectCase.Status;
        var ownApproval = subjectCase.EnsureCanApproveErasure(AdminId, TwoMembers);
        var result = subjectCase.Restore(decision);

        // Assert
        pendingStatus.ShouldBe(SubjectRequestStatus.AwaitingErasureApproval);
        ownApproval.IsFailure.ShouldBeTrue();
        result.IsSuccess.ShouldBeTrue();
        subjectCase.Status.ShouldBe(SubjectRequestStatus.Completed);
        (subjectCase.VerificationMethod, subjectCase.VerifiedBy, subjectCase.VerifiedAt, subjectCase.VerificationReference)
            .ShouldBe((IdentityVerificationMethod.KnownContactChannel, AdminId, Now.AddMinutes(1), null));
        (subjectCase.ErasureRequestedBy, subjectCase.ErasureRequestedAt, subjectCase.ErasureRequestActiveStaffCount)
            .ShouldBe((AdminId, Now.AddMinutes(2), 2));
        (subjectCase.ErasureApprovedBy, subjectCase.ErasureApprovedAt, subjectCase.ErasureApprovalActiveStaffCount)
            .ShouldBe((SecondId, Now.AddMinutes(3), 2));
        (subjectCase.ClosedBy, subjectCase.ClosedAt, subjectCase.RefusalReason).ShouldBe((SecondId, Now.AddMinutes(3), null));
        subjectCase.ErasedDraftRevisionCount.ShouldBeNull();
        subjectCase.CustomerAnonymized.ShouldBeNull();
        subjectCase.GetDomainEvents().ShouldBeEmpty();
        subjectCase.TakeUnrecordedChanges().ShouldBeEmpty();
    }

    [Fact]
    public void A_recorded_refusal_closes_the_case_as_refused_with_its_retention_exception()
    {
        // Arrange
        var subjectCase = SubjectRequestRecordedChangeTestData.RestoredAwaitingApproval(activeStaffCount: 1);
        var refusal = SubjectRequestRecordedChangeTestData.For(subjectCase, SubjectRequestAction.ErasureRefused, Now.AddMinutes(3)) with
        {
            ActiveStaffCount = 1,
            RefusalReason = SubjectRequestRefusalReason.ActiveBooking,
        };

        // Act
        var result = subjectCase.Restore(refusal);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        (subjectCase.Status, subjectCase.RefusalReason).ShouldBe((SubjectRequestStatus.Refused, SubjectRequestRefusalReason.ActiveBooking));
        subjectCase.IsClosed.ShouldBeTrue();
    }

    [Fact]
    public void A_recorded_rejection_closes_an_open_case_with_its_reason_code()
    {
        // Arrange
        var subjectCase = SubjectRequestRecordedChangeTestData.Restored(SubjectRequestKind.Access);
        var rejection = SubjectRequestRecordedChangeTestData.For(subjectCase, SubjectRequestAction.Rejected, Now.AddMinutes(1)) with
        {
            RejectionReasonCode = "reason.unverified",
        };

        // Act
        var result = subjectCase.Restore(rejection);
        var repeated = subjectCase.Restore(rejection);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        (subjectCase.Status, subjectCase.RejectionReasonCode, subjectCase.ClosedAt)
            .ShouldBe((SubjectRequestStatus.Rejected, "reason.unverified", Now.AddMinutes(1)));
        repeated.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public void Recorded_export_deliveries_complete_the_access_case_once_and_count_every_delivery()
    {
        // Arrange
        var subjectCase = SubjectRequestRecordedChangeTestData.RestoredVerified(SubjectRequestKind.Access);
        var first = SubjectRequestRecordedChangeTestData.For(subjectCase, SubjectRequestAction.ExportDelivered, Now.AddMinutes(2));
        var second = SubjectRequestRecordedChangeTestData.For(subjectCase, SubjectRequestAction.ExportDelivered, Now.AddMinutes(5)) with
        {
            ActorId = SecondId,
        };

        // Act
        var delivered = subjectCase.Restore(first);
        var deliveredAgain = subjectCase.Restore(second);

        // Assert
        delivered.IsSuccess.ShouldBeTrue();
        deliveredAgain.IsSuccess.ShouldBeTrue();
        (subjectCase.Status, subjectCase.ExportDeliveryCount, subjectCase.LastExportedAt)
            .ShouldBe((SubjectRequestStatus.Completed, 2, Now.AddMinutes(5)));
        (subjectCase.ClosedBy, subjectCase.ClosedAt).ShouldBe((AdminId, Now.AddMinutes(2)));
    }

    [Fact]
    public void A_recorded_change_of_another_case_subject_or_kind_or_with_an_unusable_actor_or_time_is_a_conflict()
    {
        // Arrange
        var subjectCase = SubjectRequestRecordedChangeTestData.Restored(SubjectRequestKind.Access);
        var verification = SubjectRequestRecordedChangeTestData.For(subjectCase, SubjectRequestAction.IdentityVerified, Now.AddMinutes(1)) with
        {
            VerificationMethod = IdentityVerificationMethod.IdentityDocumentSighted,
        };

        // Act
        Result[] results =
        [
            subjectCase.Restore(verification with { CaseId = Guid.CreateVersion7() }),
            subjectCase.Restore(verification with { SubjectCustomerId = Guid.CreateVersion7() }),
            subjectCase.Restore(verification with { Kind = SubjectRequestKind.Erasure }),
            subjectCase.Restore(verification with { ActorId = "" }),
            subjectCase.Restore(verification with { OccurredAt = Now.ToOffset(TimeSpan.FromHours(1)) }),
            subjectCase.Restore(verification with { Action = SubjectRequestAction.Opened }),
            subjectCase.Restore(verification with { VerificationMethod = null }),
            subjectCase.Restore(verification with { VerificationMethod = (IdentityVerificationMethod)99 }),
        ];

        // Assert
        foreach (var result in results)
        {
            result.Status.ShouldBe(ResultStatus.Conflict);
        }

        subjectCase.Status.ShouldBe(SubjectRequestStatus.AwaitingVerification);
    }

    [Fact]
    public void A_recorded_change_the_case_is_not_ready_for_is_a_conflict_and_changes_nothing()
    {
        // Arrange
        var access = SubjectRequestRecordedChangeTestData.RestoredVerified(SubjectRequestKind.Access);
        var unverified = SubjectRequestRecordedChangeTestData.Restored(SubjectRequestKind.Erasure);
        var verified = SubjectRequestRecordedChangeTestData.RestoredVerified(SubjectRequestKind.Erasure);
        var pending = SubjectRequestRecordedChangeTestData.RestoredAwaitingApproval(activeStaffCount: 2);
        var decision = SubjectRequestRecordedChangeTestData.For(pending, SubjectRequestAction.ErasureCompleted, Now.AddMinutes(3)) with
        {
            ActiveStaffCount = 2,
        };

        // Act
        Result[] results =
        [
            access.Restore(SubjectRequestRecordedChangeTestData.For(access, SubjectRequestAction.IdentityVerified, Now.AddMinutes(2)) with
            {
                VerificationMethod = IdentityVerificationMethod.KnownContactChannel,
            }),
            access.Restore(SubjectRequestRecordedChangeTestData.For(access, SubjectRequestAction.ErasureRequested, Now.AddMinutes(2)) with { ActiveStaffCount = 1 }),
            unverified.Restore(SubjectRequestRecordedChangeTestData.For(unverified, SubjectRequestAction.ErasureRequested, Now.AddMinutes(2)) with { ActiveStaffCount = 1 }),
            unverified.Restore(SubjectRequestRecordedChangeTestData.For(unverified, SubjectRequestAction.ExportDelivered, Now.AddMinutes(2))),
            verified.Restore(SubjectRequestRecordedChangeTestData.For(verified, SubjectRequestAction.ErasureRequested, Now.AddMinutes(2))),
            verified.Restore(SubjectRequestRecordedChangeTestData.For(verified, SubjectRequestAction.ErasureRequested, Now.AddMinutes(2)) with { ActiveStaffCount = 0 }),
            verified.Restore(SubjectRequestRecordedChangeTestData.For(verified, SubjectRequestAction.ErasureCompleted, Now.AddMinutes(2)) with { ActiveStaffCount = 1 }),
            verified.Restore(SubjectRequestRecordedChangeTestData.For(verified, SubjectRequestAction.Rejected, Now.AddMinutes(2))),
            verified.Restore(SubjectRequestRecordedChangeTestData.For(verified, SubjectRequestAction.Rejected, Now.AddMinutes(2)) with { RejectionReasonCode = "has space" }),
            pending.Restore(decision with { ActiveStaffCount = null }),
            pending.Restore(decision with { OccurredAt = Now }),
            pending.Restore(decision with { RefusalReason = SubjectRequestRefusalReason.DispositionHold }),
            pending.Restore(decision with { Action = SubjectRequestAction.ErasureRefused }),
            pending.Restore(decision with { Action = SubjectRequestAction.ErasureRefused, RefusalReason = (SubjectRequestRefusalReason)99 }),
        ];

        // Assert
        foreach (var result in results)
        {
            result.Status.ShouldBe(ResultStatus.Conflict);
        }

        (access.Status, unverified.Status, verified.Status, pending.Status).ShouldBe(
            (SubjectRequestStatus.Verified, SubjectRequestStatus.AwaitingVerification, SubjectRequestStatus.Verified, SubjectRequestStatus.AwaitingErasureApproval));
    }

    [Fact]
    public void A_case_reflects_the_changes_it_already_shows_and_no_later_one()
    {
        // Arrange
        var opened = SubjectRequestTestData.Opened(SubjectRequestKind.Erasure);
        var completed = SubjectRequestTestData.Verified(SubjectRequestKind.Erasure);
        completed.RequestErasure(AdminId, Now.AddMinutes(1), SoleAdmin).IsSuccess.ShouldBeTrue();
        completed.ApproveErasure(AdminId, Now.AddMinutes(1), SoleAdmin, SubjectErasureOutcome.Erased(0, 0)).IsSuccess.ShouldBeTrue();
        var exported = SubjectRequestTestData.Verified(SubjectRequestKind.Access);
        exported.RecordAccessExport(AdminId, Now.AddMinutes(2)).IsSuccess.ShouldBeTrue();
        var rejected = SubjectRequestTestData.Opened(SubjectRequestKind.Access);
        rejected.Reject("reason.unverified", AdminId, Now.AddMinutes(1)).IsSuccess.ShouldBeTrue();
        SubjectRequestAction[] actions = Enum.GetValues<SubjectRequestAction>();

        // Act
        var reflectedByOpened = actions.Where(action => opened.Reflects(SubjectRequestRecordedChangeTestData.For(opened, action, Now))).ToArray();
        var reflectedByCompleted = actions.Where(action => completed.Reflects(SubjectRequestRecordedChangeTestData.For(completed, action, Now))).ToArray();
        var earlierExport = exported.Reflects(SubjectRequestRecordedChangeTestData.For(exported, SubjectRequestAction.ExportDelivered, Now.AddMinutes(2)));
        var laterExport = exported.Reflects(SubjectRequestRecordedChangeTestData.For(exported, SubjectRequestAction.ExportDelivered, Now.AddMinutes(3)));
        var rejection = rejected.Reflects(SubjectRequestRecordedChangeTestData.For(rejected, SubjectRequestAction.Rejected, Now.AddMinutes(1)));
        var unknown = opened.Reflects(SubjectRequestRecordedChangeTestData.For(opened, (SubjectRequestAction)99, Now));

        // Assert
        reflectedByOpened.ShouldBe([SubjectRequestAction.Opened]);
        reflectedByCompleted.ShouldBe(
        [
            SubjectRequestAction.Opened,
            SubjectRequestAction.IdentityVerified,
            SubjectRequestAction.ErasureRequested,
            SubjectRequestAction.ErasureCompleted,
            SubjectRequestAction.ErasureRefused,
        ]);
        earlierExport.ShouldBeTrue();
        laterExport.ShouldBeFalse();
        rejection.ShouldBeTrue();
        unknown.ShouldBeFalse();
    }
}
