using System.Net;
using Microsoft.AspNetCore.Components;
using SharedKernel.Blazor;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Documents;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[TestScope(TestScope.Component)]
public sealed class DocumentDetailsActionNavigationTests : BunitContext
{
    private readonly FakeDocumentsApiClient documentsApiClient = new();

    public DocumentDetailsActionNavigationTests()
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
    [InlineData(HttpOutcomeKind.Succeeded, false)]
    [InlineData(HttpOutcomeKind.Conflict, false)]
    [InlineData(HttpOutcomeKind.Succeeded, true)]
    public async Task Earlier_acknowledgement_cannot_update_another_document_visit(HttpOutcomeKind kind, bool returnToEarlierDocument)
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var earlier = DocumentDetailsTestData.Create(DocumentStatusDto.InReview, requiresManualReview: true);
        var current = DocumentDetailsTestData.Create(DocumentStatusDto.InReview, requiresManualReview: true);
        documentsApiClient.AddDocument(earlier);
        documentsApiClient.AddDocument(current);
        var earlierParameters = ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(Details.Id)] = earlier.Id });
        var currentParameters = ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(Details.Id)] = current.Id });
        var started = new TaskCompletionSource<Guid>(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new TaskCompletionSource<HttpOutcome<GetDocumentDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        documentsApiClient.AcknowledgeHandler = id =>
        {
            started.TrySetResult(id);
            return response.Task;
        };
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, earlier.Id));

        // Act
        var pending = ManualReviewPageActions.AcknowledgeButton(cut).ClickAsync();
        var currentActionWasAvailable = false;
        await FakeDocumentsApiClient.ReleaseAfter(async () =>
        {
            var requestedId = await started.Task.WaitAsync(ct);
            requestedId.ShouldBe(earlier.Id);
            await cut.InvokeAsync(() => cut.Instance.SetParametersAsync(currentParameters));
            if (returnToEarlierDocument)
            {
                await cut.InvokeAsync(() => cut.Instance.SetParametersAsync(earlierParameters));
            }
            currentActionWasAvailable = !ManualReviewPageActions.AcknowledgeButton(cut).HasAttribute("disabled");
        }, () =>
        {
            var acknowledged = earlier with
            {
                RequiresManualReview = false,
                TemplateVersion = "earlier-acknowledgement"
            };
            response.TrySetResult(kind == HttpOutcomeKind.Succeeded
                ? HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, acknowledged)
                : new HttpOutcome<GetDocumentDto> { Kind = kind });
        });
        await pending;

        // Assert
        ManualReviewPageActions.AcknowledgeButton(cut).HasAttribute("disabled").ShouldBeFalse();
        cut.Markup.ShouldNotContain("earlier-acknowledgement", StringComparison.Ordinal);
        cut.FindAll("[role='alert']").ShouldBeEmpty();
        currentActionWasAvailable.ShouldBeTrue();
    }

    [Fact]
    public async Task Acknowledgement_still_applies_after_refreshing_the_same_document()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var document = DocumentDetailsTestData.Create(DocumentStatusDto.InReview, requiresManualReview: true);
        documentsApiClient.AddDocument(document);
        var parameters = ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(Details.Id)] = document.Id });
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new TaskCompletionSource<HttpOutcome<GetDocumentDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        documentsApiClient.AcknowledgeHandler = _ =>
        {
            started.TrySetResult();
            return response.Task;
        };
        var cut = Render<Details>(builder => builder.Add(page => page.Id, document.Id));

        // Act
        var pending = ManualReviewPageActions.AcknowledgeButton(cut).ClickAsync();
        await FakeDocumentsApiClient.ReleaseAfter(async () =>
        {
            await started.Task.WaitAsync(ct);
            await cut.InvokeAsync(() => cut.Instance.SetParametersAsync(parameters));
        }, () =>
        {
            var acknowledged = document with
            {
                RequiresManualReview = false,
                TemplateVersion = "confirmed-same-document"
            };
            response.TrySetResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, acknowledged));
        });
        await pending;

        // Assert
        cut.Markup.ShouldContain("confirmed-same-document", StringComparison.Ordinal);
        ManualReviewPageActions.ApproveButton(cut).HasAttribute("disabled").ShouldBeFalse();
    }

    [Fact]
    public async Task Earlier_regeneration_cannot_redirect_away_from_a_newer_document()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var earlier = DocumentDetailsTestData.Create(DocumentStatusDto.Finalized);
        var current = DocumentDetailsTestData.Create(DocumentStatusDto.Finalized);
        var replacement = DocumentDetailsTestData.Create(DocumentStatusDto.DraftGenerated) with
        {
            TemplateVersion = "earlier-regeneration"
        };
        documentsApiClient.AddDocument(earlier);
        documentsApiClient.AddDocument(current);
        var currentParameters = ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(Details.Id)] = current.Id });
        var started = new TaskCompletionSource<Guid>(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new TaskCompletionSource<HttpOutcome<GetDocumentDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        documentsApiClient.RegenerateHandler = id =>
        {
            started.TrySetResult(id);
            return response.Task;
        };
        var navigation = this.GetNavigationManager();
        var initialLocation = navigation.Uri;
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, earlier.Id));

        // Act
        var pending = cut.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Regenerate").ClickAsync();
        await FakeDocumentsApiClient.ReleaseAfter(async () =>
        {
            var requestedId = await started.Task.WaitAsync(ct);
            requestedId.ShouldBe(earlier.Id);
            await cut.InvokeAsync(() => cut.Instance.SetParametersAsync(currentParameters));
        }, () =>
        {
            response.TrySetResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.Created, replacement));
        });
        await pending;

        // Assert
        navigation.Uri.ShouldBe(initialLocation);
        cut.Markup.ShouldNotContain("earlier-regeneration", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Earlier_hold_placement_cannot_show_feedback_or_reload_a_newer_document()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var earlier = DocumentDetailsTestData.Create(DocumentStatusDto.Finalized);
        var current = DocumentDetailsTestData.Create(DocumentStatusDto.Finalized);
        documentsApiClient.AddDocument(earlier);
        documentsApiClient.AddDocument(current);
        var currentParameters = ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(Details.Id)] = current.Id });
        var started = new TaskCompletionSource<Guid>(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new TaskCompletionSource<HttpOutcome<GetDocumentHoldDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        documentsApiClient.PlaceHoldHandler = id =>
        {
            started.TrySetResult(id);
            return response.Task;
        };
        var cut = HoldPageActions.Render(this, earlier.Id);
        await HoldPageActions.FillPlaceForm(cut);
        await cut.Find("form[aria-labelledby='place-hold-title']").SubmitAsync();

        // Act
        var pending = cut.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Contains("Confirm placement", StringComparison.Ordinal)).ClickAsync();
        await FakeDocumentsApiClient.ReleaseAfter(async () =>
        {
            var requestedId = await started.Task.WaitAsync(ct);
            requestedId.ShouldBe(earlier.Id);
            await cut.InvokeAsync(() => cut.Instance.SetParametersAsync(currentParameters));
        }, () =>
        {
            response.TrySetResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.Created, DocumentHoldTestData.Create()));
        });
        await pending;

        // Assert
        cut.FindAll(".alert-success").ShouldBeEmpty();
        documentsApiClient.OverviewQueries.Count(query => query.DocumentId == current.Id).ShouldBe(1);
        cut.Find("form[aria-labelledby='place-hold-title']").ShouldNotBeNull();
    }

    [Fact]
    public async Task Earlier_hold_release_cannot_keep_a_dialog_or_show_feedback_on_a_newer_document()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var earlier = DocumentDetailsTestData.Create(DocumentStatusDto.Finalized);
        var current = DocumentDetailsTestData.Create(DocumentStatusDto.Finalized);
        var hold = DocumentHoldTestData.Create();
        documentsApiClient.AddDocument(earlier);
        documentsApiClient.AddDocument(current);
        documentsApiClient.Holds.Add(hold);
        var currentParameters = ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(Details.Id)] = current.Id });
        var started = new TaskCompletionSource<Guid>(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new TaskCompletionSource<HttpOutcome<GetDocumentHoldDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        documentsApiClient.ReleaseHoldHandler = id =>
        {
            started.TrySetResult(id);
            return response.Task;
        };
        var cut = HoldPageActions.Render(this, earlier.Id);
        await cut.Find($"button[aria-label='Release hold {hold.Id}']").ClickAsync();
        await cut.Find("#release-reason-code").InputAsync(new ChangeEventArgs { Value = "CLAIM-CLOSED" });

        // Act
        var pending = cut.Find("[role='dialog'] form").SubmitAsync();
        var showsDialogAfterNavigation = false;
        await FakeDocumentsApiClient.ReleaseAfter(async () =>
        {
            var requestedId = await started.Task.WaitAsync(ct);
            requestedId.ShouldBe(earlier.Id);
            await cut.InvokeAsync(() => cut.Instance.SetParametersAsync(currentParameters));
            showsDialogAfterNavigation = cut.FindAll("[role='dialog']").Count != 0;
        }, () =>
        {
            response.TrySetResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, DocumentHoldTestData.Create(released: true)));
        });
        await pending;

        // Assert
        showsDialogAfterNavigation.ShouldBeFalse();
        cut.FindAll(".alert-success").ShouldBeEmpty();
        documentsApiClient.OverviewQueries.Count(query => query.DocumentId == current.Id).ShouldBe(1);
    }
}
