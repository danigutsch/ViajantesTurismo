using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Privacy;

public sealed class SubjectRequestCaseValidationTests
{
    private const string AdminId = SubjectRequestTestData.AdminId;
    private static readonly DateTimeOffset Now = SubjectRequestTestData.Now;
    private static readonly ActiveStaff SoleAdmin = ActiveStaff.Of([AdminId]);

    [Theory]
    [InlineData("")]
    [InlineData(" admin")]
    [InlineData("admin\u0001")]
    public void Every_change_rejects_an_actor_that_is_not_an_opaque_subject(string actorId)
    {
        // Arrange
        var access = SubjectRequestTestData.Verified(SubjectRequestKind.Access);
        var erasure = SubjectRequestTestData.Verified(SubjectRequestKind.Erasure);
        var opened = SubjectRequestTestData.Opened(SubjectRequestKind.Access);

        // Act
        var open = SubjectRequestCase.Open(Guid.CreateVersion7(), SubjectRequestKind.Access, Guid.CreateVersion7(), "case-1", Now, actorId, Now);
        var verify = opened.VerifyIdentity(IdentityVerificationMethod.KnownContactChannel, "evidence-1", actorId, Now);
        var reject = opened.Reject("withdrawn", actorId, Now);
        var export = access.RecordAccessExport(actorId, Now);
        var request = erasure.RequestErasure(actorId, Now, SoleAdmin);

        // Assert
        open.Status.ShouldBe(ResultStatus.Invalid);
        verify.Status.ShouldBe(ResultStatus.Invalid);
        reject.Status.ShouldBe(ResultStatus.Invalid);
        export.Status.ShouldBe(ResultStatus.Invalid);
        request.Status.ShouldBe(ResultStatus.Invalid);
        opened.Status.ShouldBe(SubjectRequestStatus.AwaitingVerification);
    }

    [Fact]
    public void Changes_reject_a_non_UTC_instant_an_empty_identifier_and_an_overlong_code()
    {
        // Arrange
        var local = new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.FromHours(1));
        var overlong = new string('a', SubjectRequestLimits.MaxCodeLength + 1);
        var opened = SubjectRequestTestData.Opened(SubjectRequestKind.Access);

        // Act
        var emptyId = SubjectRequestCase.Open(Guid.Empty, SubjectRequestKind.Access, Guid.CreateVersion7(), "case-1", Now, AdminId, Now);
        var localTime = SubjectRequestCase.Open(Guid.CreateVersion7(), SubjectRequestKind.Access, Guid.CreateVersion7(), "case-1", local, AdminId, local);
        var longReference = SubjectRequestCase.Open(Guid.CreateVersion7(), SubjectRequestKind.Access, Guid.CreateVersion7(), overlong, Now, AdminId, Now);
        var undefinedMethod = opened.VerifyIdentity((IdentityVerificationMethod)42, "evidence-1", AdminId, Now);
        var badReason = opened.Reject("not a code", AdminId, Now);

        // Assert
        emptyId.Status.ShouldBe(ResultStatus.Invalid);
        localTime.Status.ShouldBe(ResultStatus.Invalid);
        longReference.Status.ShouldBe(ResultStatus.Invalid);
        undefinedMethod.Status.ShouldBe(ResultStatus.Invalid);
        badReason.Status.ShouldBe(ResultStatus.Invalid);
        opened.Status.ShouldBe(SubjectRequestStatus.AwaitingVerification);
    }

    [Fact]
    public void An_erasure_cannot_be_approved_before_it_is_requested_or_before_the_request_instant()
    {
        // Arrange
        var verified = SubjectRequestTestData.Verified(SubjectRequestKind.Erasure);
        var requested = SubjectRequestTestData.Verified(SubjectRequestKind.Erasure);
        requested.RequestErasure(AdminId, Now, SoleAdmin).IsSuccess.ShouldBeTrue();

        // Act
        var notRequested = verified.ApproveErasure(AdminId, Now, SoleAdmin, SubjectErasureOutcome.Erased(0, 0));
        var earlier = requested.ApproveErasure(AdminId, Now.AddMinutes(-1), SoleAdmin, SubjectErasureOutcome.Erased(0, 0));
        var badApprover = requested.ApproveErasure(" ", Now, SoleAdmin, SubjectErasureOutcome.Erased(0, 0));

        // Assert
        notRequested.Status.ShouldBe(ResultStatus.Conflict);
        earlier.Status.ShouldBe(ResultStatus.Invalid);
        badApprover.Status.ShouldBe(ResultStatus.Invalid);
        requested.Status.ShouldBe(SubjectRequestStatus.AwaitingErasureApproval);
        requested.ErasureApprovedBy.ShouldBeNull();
    }

    [Fact]
    public void A_case_names_itself_without_its_reference_and_reports_whether_it_is_closed()
    {
        // Arrange
        var subjectCase = SubjectRequestTestData.Opened(SubjectRequestKind.Access);

        // Act
        var text = subjectCase.ToString();
        var openBefore = subjectCase.IsClosed;
        subjectCase.Reject("withdrawn", AdminId, Now).IsSuccess.ShouldBeTrue();

        // Assert
        text.ShouldBe($"SubjectRequestCase {subjectCase.Id:N} [redacted]");
        text.ShouldNotContain("case-1", StringComparison.Ordinal);
        openBefore.ShouldBeFalse();
        subjectCase.IsClosed.ShouldBeTrue();
        subjectCase.ClosedBy.ShouldBe(AdminId);
    }

    [Fact]
    public void Outcomes_reject_negative_counts()
    {
        // Act
        var negative = () => SubjectErasureOutcome.Erased(-1, 0);

        // Assert
        negative.ShouldThrow<ArgumentOutOfRangeException>();
        SubjectErasureOutcome.Refused(SubjectRequestRefusalReason.ActiveBooking).IsRefused.ShouldBeTrue();
        SubjectErasureOutcome.Erased(1, 2).IsRefused.ShouldBeFalse();
    }
}
