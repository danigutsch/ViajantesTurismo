using Microsoft.AspNetCore.Components;
using SharedKernel.Blazor;
using SharedKernel.HttpClients;
using SharedKernel.Testing;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[TestScope(TestScope.Component)]
public sealed class DetailsPageHoldReleaseApprovalTests : BunitContext
{
    private readonly FakeDocumentsApiClient documentsApiClient = new();
    private readonly GetDocumentDto document = DocumentDetailsTestData.Create(DocumentStatusDto.Finalized, fields: []);

    public DetailsPageHoldReleaseApprovalTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddUiFailureReporting();
        var authorization = AddAuthorization();
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");
        Services.AddSingleton<IDocumentsApiClient>(documentsApiClient);
        SetRendererInfo(new RendererInfo("Server", true));
        documentsApiClient.AddDocument(document);
    }

    [Fact]
    public async Task With_two_active_members_a_release_request_stays_pending_and_keeps_the_hold()
    {
        // Arrange
        var hold = DocumentHoldTestData.Create();
        documentsApiClient.Holds.Add(hold);
        documentsApiClient.ReleaseRequiresApproval = true;
        var cut = HoldPageActions.Render(this, document.Id);
        await cut.Find($"button[aria-label='Release hold {hold.Id}']").ClickAsync();
        await cut.Find("#release-reason-code").InputAsync(new ChangeEventArgs { Value = "CLAIM-CLOSED" });

        // Act
        await cut.Find("[role='dialog'] form").SubmitAsync();

        // Assert
        cut.Find(".alert-success").TextContent.ShouldContain("stays in effect until a different active staff member approves it", StringComparison.Ordinal);
        cut.Find("[data-pending-release]").TextContent.ShouldContain("Release requested by actor-release", StringComparison.Ordinal);
        cut.FindAll($"button[aria-label='Release hold {hold.Id}']").ShouldBeEmpty();
        cut.Find($"button[aria-label='Approve release of hold {hold.Id}']").ShouldNotBeNull();
    }

    [Fact]
    public async Task A_different_active_member_approves_a_pending_release()
    {
        // Arrange
        var hold = DocumentHoldTestData.Create();
        documentsApiClient.Holds.Add(hold);
        documentsApiClient.ReleaseRequiresApproval = true;
        var cut = HoldPageActions.Render(this, document.Id);
        await cut.Find($"button[aria-label='Release hold {hold.Id}']").ClickAsync();
        await cut.Find("#release-reason-code").InputAsync(new ChangeEventArgs { Value = "CLAIM-CLOSED" });
        await cut.Find("[role='dialog'] form").SubmitAsync();

        // Act
        await cut.Find($"button[aria-label='Approve release of hold {hold.Id}']").ClickAsync();

        // Assert
        documentsApiClient.ApprovedReleases.ShouldHaveSingleItem().ShouldBe(hold.Id);
        cut.Find(".alert-success").TextContent.ShouldContain("released by actor-approver", StringComparison.Ordinal);
        cut.FindAll("[data-pending-release]").ShouldBeEmpty();
    }

    [Fact]
    public async Task A_rejected_self_approval_explains_that_another_member_must_approve()
    {
        // Arrange
        var hold = DocumentHoldTestData.Create();
        documentsApiClient.Holds.Add(hold);
        documentsApiClient.ReleaseRequiresApproval = true;
        documentsApiClient.ApproveReleaseFailure = HttpOutcomeKind.Conflict;
        var cut = HoldPageActions.Render(this, document.Id);
        await cut.Find($"button[aria-label='Release hold {hold.Id}']").ClickAsync();
        await cut.Find("#release-reason-code").InputAsync(new ChangeEventArgs { Value = "CLAIM-CLOSED" });
        await cut.Find("[role='dialog'] form").SubmitAsync();

        // Act
        await cut.Find($"button[aria-label='Approve release of hold {hold.Id}']").ClickAsync();

        // Assert
        cut.Find(".alert-danger").TextContent.ShouldContain("A different active staff member must approve this release", StringComparison.Ordinal);
        cut.Find("[data-pending-release]").ShouldNotBeNull();
    }
}
