using Microsoft.AspNetCore.Components;
using SharedKernel.Blazor;
using SharedKernel.HttpClients;
using SharedKernel.Testing;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[TestScope(TestScope.Component)]
public sealed class DetailsPageHoldReleaseWithdrawalTests : BunitContext
{
    private readonly FakeDocumentsApiClient documentsApiClient = new();
    private readonly GetDocumentDto document = DocumentDetailsTestData.Create(DocumentStatusDto.Finalized, fields: []);

    public DetailsPageHoldReleaseWithdrawalTests()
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
    public async Task A_pending_release_request_is_withdrawn_and_the_hold_can_be_released_again()
    {
        // Arrange
        var hold = DocumentHoldTestData.Create();
        documentsApiClient.Holds.Add(hold);
        documentsApiClient.ReleaseRequiresApproval = true;
        var cut = HoldPageActions.Render(this, document.Id);
        await HoldPageActions.RequestRelease(cut, hold.Id);

        // Act
        await cut.Find($"button[aria-label='Withdraw release request of hold {hold.Id}']").ClickAsync();

        // Assert
        documentsApiClient.WithdrawnReleases.ShouldHaveSingleItem().ShouldBe(hold.Id);
        documentsApiClient.ApprovedReleases.ShouldBeEmpty();
        var status = cut.Find(".alert-success").TextContent;
        status.ShouldContain("withdrawn and recorded in the audit trail", StringComparison.Ordinal);
        status.ShouldContain("The hold stays in effect", StringComparison.Ordinal);
        cut.FindAll("[data-pending-release]").ShouldBeEmpty();
        cut.Find($"button[aria-label='Release hold {hold.Id}']").ShouldNotBeNull();
    }

    [Fact]
    public async Task A_withdrawal_without_a_pending_request_explains_the_conflict()
    {
        // Arrange
        var hold = DocumentHoldTestData.Create();
        documentsApiClient.Holds.Add(hold);
        documentsApiClient.ReleaseRequiresApproval = true;
        documentsApiClient.WithdrawReleaseFailure = HttpOutcomeKind.Conflict;
        var cut = HoldPageActions.Render(this, document.Id);
        await HoldPageActions.RequestRelease(cut, hold.Id);

        // Act
        await cut.Find($"button[aria-label='Withdraw release request of hold {hold.Id}']").ClickAsync();

        // Assert
        cut.Find(".alert-danger").TextContent.ShouldContain("This hold has no pending release request", StringComparison.Ordinal);
        cut.FindAll(".alert-success").ShouldBeEmpty();
    }

    [Fact]
    public async Task A_failed_withdrawal_keeps_the_pending_request_and_reports_the_failure()
    {
        // Arrange
        var hold = DocumentHoldTestData.Create();
        documentsApiClient.Holds.Add(hold);
        documentsApiClient.ReleaseRequiresApproval = true;
        documentsApiClient.WithdrawReleaseFailure = HttpOutcomeKind.TransportFailure;
        var cut = HoldPageActions.Render(this, document.Id);
        await HoldPageActions.RequestRelease(cut, hold.Id);

        // Act
        await cut.Find($"button[aria-label='Withdraw release request of hold {hold.Id}']").ClickAsync();

        // Assert
        cut.Find(".alert-danger").TextContent.ShouldContain("The release request could not be withdrawn", StringComparison.Ordinal);
        cut.Find("[data-pending-release]").ShouldNotBeNull();
    }
}
