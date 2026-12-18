using SharedKernel.Testing;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
public sealed class DocumentHoldReleaseApprovalEndpointTests
{
    [Fact]
    public async Task With_two_active_members_a_release_is_pending_and_its_requester_cannot_approve_it()
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        var holds = new InMemoryDispositionHoldStore();
        var staff = new InMemoryStaffDirectoryStore();
        var now = TimeProvider.System.GetUtcNow();
        staff.Add(StaffMember.RegisterInitial("test-user", "Admin", now).Value);
        staff.Add(StaffMember.Register(Guid.CreateVersion7(), "second-admin", "Second", StaffRole.Admin, "test-user", now, ActiveStaff.Of(["test-user"])).Value);
        await using var factory = DocumentHoldTestHost.Create(documentId, holds, staff: staff);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var ct = TestContext.Current.CancellationToken;
        using var placeContent = new StringContent(
            """{"id":"01980000-0000-7000-8000-000000000003","basis":"LegalClaim","purposeCode":"purpose.claim-001","authorityReference":"authority:case-0001","reviewDueAt":"2999-01-01T00:00:00Z"}""",
            System.Text.Encoding.UTF8, "application/json");
        using var placed = await client.PostAsync(new Uri($"/api/v1/documents/{documentId}/holds", UriKind.Relative), placeContent, ct);
        var holdId = holds.Holds.ShouldHaveSingleItem().Id;
        using var releaseContent = new StringContent($$"""{"id":"{{Guid.CreateVersion7()}}","reasonCode":"reason.case-closed"}""", System.Text.Encoding.UTF8, "application/json");

        // Act
        using var release = await client.PostAsync(new Uri($"/api/v1/documents/{documentId}/holds/{holdId}/release", UriKind.Relative), releaseContent, ct);
        var pending = await release.Content.ReadFromJsonAsync<GetDocumentHoldDto>(ct);
        using var selfApproval = await client.PostAsync(new Uri($"/api/v1/documents/{documentId}/holds/{holdId}/release/approve", UriKind.Relative), null, ct);

        // Assert
        placed.StatusCode.ShouldBe(HttpStatusCode.Created);
        release.StatusCode.ShouldBe(HttpStatusCode.OK);
        var read = pending.ShouldNotBeNull();
        read.ReleasedAt.ShouldBeNull();
        read.IsRestraining.ShouldBeTrue();
        read.PendingRelease.ShouldNotBeNull().ActiveStaffCount.ShouldBe(2);
        selfApproval.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        holds.Holds.ShouldHaveSingleItem().IsReleased.ShouldBeFalse();
    }

    [Theory]
    [InlineData("Operator", HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_the_hold_permission_may_approve_a_release(string? role, HttpStatusCode expected)
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        await using var factory = DocumentHoldTestHost.Create(documentId, new InMemoryDispositionHoldStore());
        using var client = factory.CreateClient();
        if (role is not null)
        {
            AdminApiTestHost.ConfigureAuthenticatedClient(client, role);
        }

        // Act
        using var response = await client.PostAsync(
            new Uri($"/api/v1/documents/{documentId}/holds/{Guid.CreateVersion7()}/release/approve", UriKind.Relative), null, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expected);
    }
}
