using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Application.Privacy;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Staff;

/// <summary>One person with only the Admin role places and releases legal holds and requests and approves erasures alone.</summary>
public sealed class SoleAdminHoldAndErasureControlsTests
{
    [Theory]
    [InlineData(SoleAdminDirectoryState.NotRegistered)]
    [InlineData(SoleAdminDirectoryState.InitialMemberOnly)]
    [InlineData(SoleAdminDirectoryState.SecondMemberDeactivated)]
    [InlineData(SoleAdminDirectoryState.OperatorAndReaderRegistered)]
    public async Task A_sole_admin_places_and_releases_a_legal_hold_alone_and_the_request_records_one_active_member(SoleAdminDirectoryState state)
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        SoleAdminDirectoryTestData.Fill(harness.StaffStore, state, DocumentHoldHarness.ActorId, harness.Now);
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);

        // Act
        var released = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);

        // Assert
        released.IsSuccess.ShouldBeTrue();
        released.Value.IsReleased.ShouldBeTrue();
        var request = harness.Releases.Requests.ShouldHaveSingleItem();
        request.RequestActiveStaffCount.ShouldBe(1);
        request.ApprovalActiveStaffCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(SoleAdminDirectoryState.NotRegistered)]
    [InlineData(SoleAdminDirectoryState.InitialMemberOnly)]
    [InlineData(SoleAdminDirectoryState.SecondMemberDeactivated)]
    [InlineData(SoleAdminDirectoryState.OperatorAndReaderRegistered)]
    public async Task A_sole_admin_requests_and_approves_an_erasure_alone_and_the_case_records_one_active_member(SoleAdminDirectoryState state)
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        SoleAdminDirectoryTestData.Fill(harness.Staff, state, SubjectRequestTestData.AdminId, harness.Clock.GetUtcNow());
        var caseId = await SubjectRequestHandlerTestData.VerifiedCase(harness, "Erasure", ct);

        // Act
        var erased = await harness.RequestErasure.Handle(new RequestSubjectErasureCommand(caseId, SubjectRequestTestData.AdminId), ct);

        // Assert
        erased.IsSuccess.ShouldBeTrue();
        var subjectCase = harness.Cases.Cases.ShouldHaveSingleItem();
        subjectCase.Status.ShouldBe(SubjectRequestStatus.Completed);
        subjectCase.ErasureRequestActiveStaffCount.ShouldBe(1);
        subjectCase.ErasureApprovalActiveStaffCount.ShouldBe(1);
    }

    [Fact]
    public async Task Ensuring_the_initial_member_after_a_decision_registered_the_admin_keeps_one_member_and_the_decision_count_of_one()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;
        var firstDecision = await harness.Reader.ForDecision(StaffDirectoryHarness.AdminId, ct);

        // Act
        var ensured = await harness.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, "Ana Admin"), ct);
        var secondDecision = await harness.Reader.ForDecision(StaffDirectoryHarness.AdminId, ct);

        // Assert
        ensured.IsSuccess.ShouldBeTrue();
        firstDecision.Count.ShouldBe(1);
        secondDecision.Count.ShouldBe(1);
        harness.Store.Members.ShouldHaveSingleItem().DisplayName.ShouldBe(StaffingReader.InitialDisplayName);
    }
}
