using System.Net;
using Microsoft.AspNetCore.Components;
using SharedKernel.Blazor;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Documents;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[TestScope(TestScope.Component)]
public sealed class DocumentDetailsNavigationTests : BunitContext
{
    private readonly FakeDocumentsApiClient documentsApiClient = new();

    public DocumentDetailsNavigationTests()
    {
        Services.AddUiFailureReporting();
        var authorization = AddAuthorization();
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");
        Services.AddSingleton<IDocumentsApiClient>(documentsApiClient);
        SetRendererInfo(new RendererInfo("Server", true));
    }

    [Fact]
    public async Task Earlier_preview_cannot_replace_a_newer_preview_or_its_download_link()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var earlier = DocumentDetailsTestData.Create(DocumentStatusDto.Finalized, hasFinalizedArtifact: true) with
        {
            TemplateVersion = "earlier-preview"
        };
        var current = DocumentDetailsTestData.Create(DocumentStatusDto.Finalized, hasFinalizedArtifact: true) with
        {
            TemplateVersion = "current-preview"
        };
        var earlierParameters = ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(Details.Id)] = earlier.Id });
        var currentParameters = ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(Details.Id)] = current.Id });
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new TaskCompletionSource<HttpOutcome<GetDocumentDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        documentsApiClient.AddDocument(earlier);
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, earlier.Id));
        documentsApiClient.GetDocumentHandler = id =>
        {
            if (id == earlier.Id)
            {
                started.TrySetResult();
                return response.Task;
            }
            return Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, current));
        };

        // Act
        var earlierRead = cut.InvokeAsync(() => cut.Instance.SetParametersAsync(earlierParameters));
        await FakeDocumentsApiClient.ReleaseAfter(async () =>
        {
            await started.Task.WaitAsync(ct);
            await cut.InvokeAsync(() => cut.Instance.SetParametersAsync(currentParameters));
        }, () =>
        {
            response.TrySetResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, earlier));
        });
        await earlierRead;

        // Assert
        cut.Markup.ShouldContain("current-preview", StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("earlier-preview", StringComparison.Ordinal);
        cut.Find("a[download]").GetAttribute("href").ShouldBe($"/documents/{current.Id}/download");

        // Act
        current = current with
        {
            TemplateVersion = "refreshed-preview"
        };
        await cut.InvokeAsync(() => cut.Instance.SetParametersAsync(currentParameters));

        // Assert
        cut.Markup.ShouldContain("refreshed-preview", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Earlier_holds_cannot_replace_or_finish_loading_a_newer_documents_holds(bool finishCurrentFirst)
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var earlier = DocumentDetailsTestData.Create(DocumentStatusDto.Finalized);
        var current = DocumentDetailsTestData.Create(DocumentStatusDto.Finalized);
        var earlierParameters = ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(Details.Id)] = earlier.Id });
        var currentParameters = ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(Details.Id)] = current.Id });
        var earlierStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var currentStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var earlierResponse = new TaskCompletionSource<HttpOutcome<GetDocumentHoldOverviewPageDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var currentResponse = new TaskCompletionSource<HttpOutcome<GetDocumentHoldOverviewPageDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var earlierHold = DocumentHoldTestData.OverviewPage(
            [new GetDocumentHoldOverviewItemDto { DocumentId = earlier.Id, LineageId = earlier.Id, Hold = DocumentHoldTestData.Create(purposeCode: "EARLIER-HOLD") }],
            hasMore: false) with
        {
            IsLineageRestrained = true
        };
        var currentHold = DocumentHoldTestData.OverviewPage(
            [new GetDocumentHoldOverviewItemDto { DocumentId = current.Id, LineageId = current.Id, Hold = DocumentHoldTestData.Create(purposeCode: "CURRENT-HOLD") }],
            hasMore: false) with
        {
            IsLineageRestrained = true
        };
        documentsApiClient.AddDocument(earlier);
        documentsApiClient.AddDocument(current);
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, earlier.Id));
        documentsApiClient.AsyncOverviewHandler = query =>
        {
            if (query.DocumentId == earlier.Id)
            {
                earlierStarted.TrySetResult();
                return earlierResponse.Task;
            }
            currentStarted.TrySetResult();
            return currentResponse.Task;
        };

        // Act
        var earlierRead = cut.InvokeAsync(() => cut.Instance.SetParametersAsync(earlierParameters));
        var markupAfterEarlierResponse = string.Empty;
        await FakeDocumentsApiClient.ReleaseAfter(async () =>
        {
            await earlierStarted.Task.WaitAsync(ct);
            var currentRead = cut.InvokeAsync(() => cut.Instance.SetParametersAsync(currentParameters));
            await currentStarted.Task.WaitAsync(ct);
            if (finishCurrentFirst)
            {
                currentResponse.TrySetResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, currentHold));
                await currentRead;
            }

            earlierResponse.TrySetResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, earlierHold));
            await earlierRead;
            markupAfterEarlierResponse = cut.Markup;
            currentResponse.TrySetResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, currentHold));
            await currentRead;
        }, () =>
        {
            earlierResponse.TrySetResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, earlierHold));
            currentResponse.TrySetResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, currentHold));
        });

        // Assert
        markupAfterEarlierResponse.ShouldNotContain("EARLIER-HOLD", StringComparison.Ordinal);
        var showedCurrentHold = markupAfterEarlierResponse.Contains("CURRENT-HOLD", StringComparison.Ordinal);
        showedCurrentHold.ShouldBe(finishCurrentFirst);
        var stillLoading = markupAfterEarlierResponse.Contains("Loading holds", StringComparison.Ordinal);
        stillLoading.ShouldBe(!finishCurrentFirst);
        cut.Markup.ShouldNotContain("EARLIER-HOLD", StringComparison.Ordinal);
        cut.Markup.ShouldContain("CURRENT-HOLD", StringComparison.Ordinal);
    }
}
