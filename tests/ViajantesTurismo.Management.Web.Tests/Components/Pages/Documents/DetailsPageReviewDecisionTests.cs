using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using SharedKernel.Blazor;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Documents;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class DetailsPageReviewDecisionTests : BunitContext
{
    private readonly FakeDocumentsApiClient documentsApiClient = new();

    public DetailsPageReviewDecisionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddUiFailureReporting();
        var authorization = AddAuthorization();
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");
        Services.AddSingleton<IDocumentsApiClient>(documentsApiClient);
        SetRendererInfo(new RendererInfo("Server", true));
    }

    [Theory]
    [InlineData(DocumentStatusDto.InReview, "Request changes", "RequestChanges", DocumentStatusDto.ChangesRequested)]
    [InlineData(DocumentStatusDto.InReview, "Approve", "Approve", DocumentStatusDto.Approved)]
    [InlineData(DocumentStatusDto.Approved, "Request changes", "RequestChanges", DocumentStatusDto.ChangesRequested)]
    [InlineData(DocumentStatusDto.Approved, "Finalize", "Finalize", DocumentStatusDto.Finalized)]
    [InlineData(DocumentStatusDto.Finalized, "Void", "Void", DocumentStatusDto.Voided)]
    public async Task A_review_decision_is_sent_for_the_document_and_shows_its_new_status(
        DocumentStatusDto status, string button, string decision, DocumentStatusDto decided)
    {
        // Arrange
        var document = DocumentDetailsTestData.Create(status);
        documentsApiClient.AddDocument(document);
        documentsApiClient.DecidedDocument = document with
        {
            Status = decided
        };
        var cut = HoldPageActions.Render(this, document.Id);
        var action = cut.FindAll("[aria-label='Document actions'] button").ShouldHaveSingleItem(candidate => candidate.TextContent.Trim() == button);

        // Act
        await action.ClickAsync();

        // Assert
        documentsApiClient.ReviewDecisions.ShouldBe([(decision, document.Id)]);
        cut.FindAll("dd")[0].TextContent.Trim().ShouldBe(decided.ToString());
    }

    [Fact]
    public async Task A_second_acknowledgement_is_ignored_while_the_first_is_pending()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var document = DocumentDetailsTestData.Create(DocumentStatusDto.InReview, requiresManualReview: true);
        documentsApiClient.AddDocument(document);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new TaskCompletionSource<HttpOutcome<GetDocumentDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        documentsApiClient.AcknowledgeHandler = _ =>
        {
            started.TrySetResult();
            return response.Task;
        };
        var cut = HoldPageActions.Render(this, document.Id);

        // Act
        var pending = ManualReviewPageActions.AcknowledgeButton(cut).ClickAsync();
        await FakeDocumentsApiClient.ReleaseAfter(async () =>
        {
            await started.Task.WaitAsync(ct);
            await ManualReviewPageActions.AcknowledgeButton(cut).TriggerEventAsync("onclick", new MouseEventArgs());
        }, () => response.TrySetResult(HttpOutcomeMapper.Succeeded(System.Net.HttpStatusCode.OK, document with { RequiresManualReview = false })));
        await pending;

        // Assert
        documentsApiClient.AcknowledgedDocumentIds.ShouldBe([document.Id]);
        cut.FindAll("#manual-review-heading").ShouldBeEmpty();
    }

    [Fact]
    public async Task A_second_regeneration_is_ignored_while_the_first_is_pending()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var document = DocumentDetailsTestData.Create(DocumentStatusDto.Finalized);
        documentsApiClient.AddDocument(document);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new TaskCompletionSource<HttpOutcome<GetDocumentDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        documentsApiClient.RegenerateHandler = _ =>
        {
            started.TrySetResult();
            return response.Task;
        };
        var cut = HoldPageActions.Render(this, document.Id);
        var regenerate = cut.FindAll("[aria-label='Document actions'] button").ShouldHaveSingleItem(candidate => candidate.TextContent.Trim() == "Regenerate");

        // Act
        var pending = regenerate.ClickAsync();
        await FakeDocumentsApiClient.ReleaseAfter(async () =>
        {
            await started.Task.WaitAsync(ct);
            var repeated = cut.FindAll("[aria-label='Document actions'] button").ShouldHaveSingleItem(candidate => candidate.TextContent.Trim() == "Regenerate");
            await repeated.TriggerEventAsync("onclick", new MouseEventArgs());
        }, () => response.TrySetResult(HttpOutcomeMapper.Succeeded(System.Net.HttpStatusCode.OK, document)));
        await pending;

        // Assert
        documentsApiClient.RegenerationKeys.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task A_tour_document_without_a_source_has_no_back_link()
    {
        // Arrange
        var document = DocumentDetailsTestData.Create(DocumentStatusDto.InReview) with
        {
            BookingId = null,
            TourId = null
        };
        documentsApiClient.AddDocument(document);

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));

        // Assert
        cut.FindAll("a").Count(link => link.TextContent.StartsWith("Back to", StringComparison.Ordinal)).ShouldBe(0);
    }
}
