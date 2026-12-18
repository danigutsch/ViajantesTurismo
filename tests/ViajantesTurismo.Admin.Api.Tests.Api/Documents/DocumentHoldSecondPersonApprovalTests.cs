using SharedKernel.Testing;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing.Fakes;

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
        var documentId = Guid.CreateVersion7();
        var staff = new InMemoryStaffDirectoryStore();
        var now = TimeProvider.System.GetUtcNow();
        staff.Add(StaffMember.RegisterInitial("test-user", "Admin", now).Value);
        staff.Add(StaffMember.Register(Guid.CreateVersion7(), "second-admin", "Second", StaffRole.Admin, "test-user", now, ActiveStaff.Of(["test-user"])).Value);
        var hosts = new SharedReleaseHoldHost(documentId, staff);
        await using var requesterHost = hosts.For("test-user");
        await using var approverHost = hosts.For("second-admin");
        using var requester = requesterHost.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(requester, "Admin");
        using var approver = approverHost.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(approver, "Admin");
        using var placeContent = new StringContent(
            """{"id":"01980000-0000-7000-8000-000000000003","basis":"LegalClaim","purposeCode":"purpose.claim-001","authorityReference":"authority:case-0001","reviewDueAt":"2999-01-01T00:00:00Z"}""",
            System.Text.Encoding.UTF8, "application/json");
        using var placed = await requester.PostAsync(new Uri($"/api/v1/documents/{documentId}/holds", UriKind.Relative), placeContent, ct);
        var holdId = hosts.Holds.Holds.ShouldHaveSingleItem().Id;
        using var releaseContent = new StringContent($$"""{"id":"{{Guid.CreateVersion7()}}","reasonCode":"reason.case-closed"}""", System.Text.Encoding.UTF8, "application/json");
        using var release = await requester.PostAsync(new Uri($"/api/v1/documents/{documentId}/holds/{holdId}/release", UriKind.Relative), releaseContent, ct);

        // Act
        using var approval = await approver.PostAsync(new Uri($"/api/v1/documents/{documentId}/holds/{holdId}/release/approve", UriKind.Relative), null, ct);
        var approved = await approval.Content.ReadFromJsonAsync<GetDocumentHoldDto>(ct);

        // Assert
        placed.StatusCode.ShouldBe(HttpStatusCode.Created);
        release.StatusCode.ShouldBe(HttpStatusCode.OK);
        approval.StatusCode.ShouldBe(HttpStatusCode.OK);
        var read = approved.ShouldNotBeNull();
        read.ReleasedAt.ShouldNotBeNull();
        read.IsRestraining.ShouldBeFalse();
        hosts.Holds.Holds.ShouldHaveSingleItem().IsReleased.ShouldBeTrue();
    }
}
