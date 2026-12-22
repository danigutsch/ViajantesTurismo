using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Staff;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
public sealed class DocumentHoldReleaseApprovalEndpointTests
{
    [Fact]
    public async Task With_two_active_members_a_release_is_pending_and_its_requester_cannot_approve_it()
    {
        // Arrange
        await using var api = DocumentHoldScenario.Create(staff: StaffDirectoryStates.TwoActiveAdmins());
        var ct = TestContext.Current.CancellationToken;
        var holdId = await api.PlaceHold(ct);
        using var releaseContent = DocumentHoldRequests.Release();

        // Act
        using var release = await api.Client.PostAsync(api.HoldRoute(holdId, "release"), releaseContent, ct);
        var pending = await release.Content.ReadFromJsonAsync<GetDocumentHoldDto>(ct);
        using var selfApproval = await api.Client.PostAsync(api.HoldRoute(holdId, "release/approve"), null, ct);

        // Assert
        release.StatusCode.ShouldBe(HttpStatusCode.OK);
        var read = pending.ShouldNotBeNull();
        read.ReleasedAt.ShouldBeNull();
        read.IsRestraining.ShouldBeTrue();
        read.PendingRelease.ShouldNotBeNull().ActiveStaffCount.ShouldBe(2);
        selfApproval.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        api.Holds.Holds.ShouldHaveSingleItem().IsReleased.ShouldBeFalse();
    }

    [Theory]
    [InlineData("Operator", HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_the_hold_permission_may_approve_a_release(string? role, HttpStatusCode expected)
    {
        // Arrange
        await using var api = DocumentHoldScenario.Create(role);

        // Act
        using var response = await api.Client.PostAsync(api.HoldRoute(Guid.CreateVersion7(), "release/approve"), null, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expected);
    }
}
