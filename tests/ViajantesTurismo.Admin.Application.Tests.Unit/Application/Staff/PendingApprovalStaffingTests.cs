using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Application.Privacy;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Staff;

/// <summary>A request made while two members were active keeps its second-person requirement when the directory shrinks.</summary>
public sealed class PendingApprovalStaffingTests
{
    [Fact]
    public async Task An_erasure_requested_with_two_active_members_still_needs_a_second_person_after_a_deactivation()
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
        approved.ShouldBe(SubjectRequestErrors.IndependentApproverRequired());
        harness.Cases.Cases.ShouldHaveSingleItem().Status.ShouldBe(SubjectRequestStatus.AwaitingErasureApproval);
    }

    [Fact]
    public async Task A_hold_release_proposed_with_two_active_members_still_needs_a_second_person_after_a_deactivation()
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
        result.ShouldBe(DocumentHoldReleaseErrors.IndependentApproverRequired().ConvertError<SharedKernel.DispositionHold.Hold>());
        harness.Store.Holds.ShouldHaveSingleItem().IsReleased.ShouldBeFalse();
    }

    [Fact]
    public async Task A_payment_account_created_with_two_active_members_still_needs_a_second_person_after_a_deactivation()
    {
        // Arrange
        var staffing = await PendingApprovalStaffingTestData.StaffingAfterTheReviewerLeft(TestContext.Current.CancellationToken);
        var account = StaffingAwareReviewTestData.DraftAccount();

        // Act
        var verified = StaffingAwareReviewTestData.Verify(account, "owner", staffing);

        // Assert
        staffing.Count.ShouldBe(1);
        verified.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task A_schedule_drafted_with_two_active_members_still_needs_a_second_person_after_a_deactivation()
    {
        // Arrange
        var staffing = await PendingApprovalStaffingTestData.StaffingAfterTheReviewerLeft(TestContext.Current.CancellationToken);
        var scenario = new PaymentScenario();
        var schedule = StaffingAwareReviewTestData.DraftSchedule(scenario);

        // Act
        var approved = StaffingAwareReviewTestData.ApproveSchedule(scenario, schedule, "owner", staffing);

        // Assert
        approved.ShouldBe(FinancialErrors.IndependentReviewRequired().ConvertError<Guid>());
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
