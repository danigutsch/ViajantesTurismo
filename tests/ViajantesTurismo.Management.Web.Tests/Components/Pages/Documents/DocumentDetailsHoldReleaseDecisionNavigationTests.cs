using System.Net;
using Microsoft.AspNetCore.Components;
using SharedKernel.HttpClients;
using SharedKernel.Testing;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[TestScope(TestScope.Component)]
public sealed class DocumentDetailsHoldReleaseDecisionNavigationTests : BunitContext
{
    private readonly FakeDocumentsApiClient documentsApiClient = new();

    public DocumentDetailsHoldReleaseDecisionNavigationTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        this.AddAdminDocumentServices(documentsApiClient);
        SetRendererInfo(new RendererInfo("Server", true));
    }

    [Theory]
    [InlineData("Approve release of hold")]
    [InlineData("Withdraw release request of hold")]
    public async Task Earlier_release_decision_cannot_show_feedback_or_block_a_newer_document(string decisionLabel)
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var earlier = DocumentDetailsTestData.Create(DocumentStatusDto.Finalized);
        var current = DocumentDetailsTestData.Create(DocumentStatusDto.Finalized);
        var hold = DocumentHoldTestData.Create();
        documentsApiClient.AddDocument(earlier);
        documentsApiClient.AddDocument(current);
        documentsApiClient.Holds.Add(hold);
        documentsApiClient.ReleaseRequiresApproval = true;
        var currentParameters = DocumentDetailsPageActions.ParametersFor(current.Id);
        var slowApi = new PendingDocumentsReply<GetDocumentHoldDto>();
        documentsApiClient.ApproveReleaseHandler = slowApi.Receive;
        documentsApiClient.WithdrawReleaseHandler = slowApi.Receive;
        var cut = HoldPageActions.Render(this, earlier.Id);
        await HoldPageActions.RequestRelease(cut, hold.Id);
        var decision = $"button[aria-label='{decisionLabel} {hold.Id}']";

        // Act
        var pending = cut.Find(decision).ClickAsync();
        var decisionWasAvailableAfterNavigation = false;
        await FakeDocumentsApiClient.ReleaseAfter(async () =>
        {
            var requestedId = await slowApi.WaitUntilRequested(ct);
            requestedId.ShouldBe(earlier.Id);
            await cut.InvokeAsync(() => cut.Instance.SetParametersAsync(currentParameters));
            decisionWasAvailableAfterNavigation = !cut.Find(decision).HasAttribute("disabled");
        }, () => slowApi.Reply(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, DocumentHoldTestData.Create(released: true))));
        await pending;

        // Assert
        decisionWasAvailableAfterNavigation.ShouldBeTrue();
        cut.FindAll(".alert-success").ShouldBeEmpty();
        var currentHoldReads = documentsApiClient.OverviewQueries.Count(query => query.DocumentId == current.Id);
        currentHoldReads.ShouldBe(1);
    }
}
