using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;
using ViajantesTurismo.Admin.Api.Tests.Api.Staff;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Covers a second member approving the release another member requested.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
public sealed class DocumentHoldSecondPersonApprovalTests
{
    [Fact]
    public async Task A_second_member_approves_the_pending_release_and_the_hold_is_answered_as_released()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var staff = StaffDirectoryStates.TwoActiveAdmins();
        var shared = new SharedHoldState();
        await using var requester = DocumentHoldScenario.Create(staff: staff, shared: shared, configure: services => SubjectClaimRewriter.Apply(services, "test-user"));
        await using var approver = DocumentHoldScenario.Create(staff: staff, shared: shared, configure: services => SubjectClaimRewriter.Apply(services, "second-admin"));
        var holdId = await requester.PlaceHold(ct);
        await requester.RequestRelease(holdId, ct);

        // Act
        using var approval = await approver.Client.PostAsync(approver.HoldRoute(holdId, "release/approve"), null, ct);
        var approved = await approval.Content.ReadFromJsonAsync<GetDocumentHoldDto>(ct);

        // Assert
        approval.StatusCode.ShouldBe(HttpStatusCode.OK);
        var read = approved.ShouldNotBeNull();
        read.ReleasedAt.ShouldNotBeNull();
        read.IsRestraining.ShouldBeFalse();
        shared.Holds.Holds.ShouldHaveSingleItem().IsReleased.ShouldBeTrue();
    }
}
