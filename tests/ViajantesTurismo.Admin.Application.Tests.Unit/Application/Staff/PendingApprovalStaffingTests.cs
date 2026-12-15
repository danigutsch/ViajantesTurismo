using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Application.Privacy;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Staff;

/// <summary>Only the current active staff decides: a request made while two members were active is completed alone once one member is left.</summary>
public sealed class PendingApprovalStaffingTests
{
    [Fact]
    public async Task An_erasure_requested_with_two_active_members_is_approved_alone_after_a_deactivation()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        harness.AddSecondStaffMember();
        var ct = TestContext.Current.CancellationToken;
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Erasure", ct);
        (await harness.RequestErasure.Handle(new RequestSubjectErasureCommand(caseId, SubjectRequestTestData.AdminId), ct)).IsSuccess.ShouldBeTrue();
        harness.Clock.CurrentInstant += TimeSpan.FromHours(1);
        PendingApprovalStaffingTestData.DeactivateOthers(harness.Staff, SubjectRequestTestData.AdminId, harness.Clock.GetUtcNow());

        // Act
        var approved = await harness.ApproveErasure.Handle(new ApproveSubjectErasureCommand(caseId, SubjectRequestTestData.AdminId), ct);

        // Assert
        approved.IsSuccess.ShouldBeTrue();
        var subjectCase = harness.Cases.Cases.ShouldHaveSingleItem();
        subjectCase.Status.ShouldBe(SubjectRequestStatus.Completed);
        subjectCase.ErasureRequestActiveStaffCount.ShouldBe(2);
        subjectCase.ErasureApprovalActiveStaffCount.ShouldBe(1);
    }

    [Fact]
    public async Task A_hold_release_proposed_with_two_active_members_is_approved_alone_after_a_deactivation()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        harness.AddActiveStaff(DocumentHoldHarness.ActorId, DocumentHoldHarness.SecondActorId);
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        _ = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);
        harness.Clock.CurrentInstant += TimeSpan.FromHours(1);
        PendingApprovalStaffingTestData.DeactivateOthers(harness.StaffStore, DocumentHoldHarness.ActorId, harness.Clock.GetUtcNow());

        // Act
        var result = await harness.ApproveRelease.Handle(harness.CreateApproveReleaseCommand(placed.Value.Id, DocumentHoldHarness.ActorId), ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        harness.Store.Holds.ShouldHaveSingleItem().IsReleased.ShouldBeTrue();
        harness.Releases.Requests.ShouldHaveSingleItem().ApprovalActiveStaffCount.ShouldBe(1);
    }

    [Fact]
    public async Task A_payment_account_created_with_two_active_members_is_verified_alone_after_a_deactivation()
    {
        // Arrange
        var staffing = await PendingApprovalStaffingTestData.StaffingAfterTheReviewerLeft(TestContext.Current.CancellationToken);
        var account = StaffingAwareReviewTestData.DraftAccount();

        // Act
        var verified = StaffingAwareReviewTestData.Verify(account, "owner", staffing);

        // Assert
        staffing.Count.ShouldBe(1);
        verified.IsSuccess.ShouldBeTrue();
        account.Current.VerifiedActiveStaffCount.ShouldBe(1);
    }

    [Fact]
    public async Task A_schedule_drafted_with_two_active_members_is_approved_alone_after_a_deactivation()
    {
        // Arrange
        var staffing = await PendingApprovalStaffingTestData.StaffingAfterTheReviewerLeft(TestContext.Current.CancellationToken);
        var scenario = new PaymentScenario();
        var schedule = StaffingAwareReviewTestData.DraftSchedule(scenario);

        // Act
        var approved = StaffingAwareReviewTestData.ApproveSchedule(scenario, schedule, "owner", staffing);

        // Assert
        approved.IsSuccess.ShouldBeTrue();
        scenario.History.ApprovedSchedule.ShouldNotBeNull().Approval.ShouldNotBeNull().ActiveStaffCount.ShouldBe(1);
    }

    [Fact]
    public async Task A_record_created_after_the_deactivation_is_approved_by_the_sole_member()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var store = PendingApprovalStaffingTestData.TwoMembers(PaymentScenario.Now.AddDays(-2));
        PendingApprovalStaffingTestData.DeactivateOthers(store, "owner", PaymentScenario.Now.AddDays(-1));
        var staffing = await new StaffingReader(store, new FakeTimeProvider(PaymentScenario.Now)).ForDecision("owner", ct);
        var account = StaffingAwareReviewTestData.DraftAccount();

        // Act
        var verified = StaffingAwareReviewTestData.Verify(account, "owner", staffing);

        // Assert
        verified.IsSuccess.ShouldBeTrue();
        account.Current.VerifiedActiveStaffCount.ShouldBe(1);
    }
}
