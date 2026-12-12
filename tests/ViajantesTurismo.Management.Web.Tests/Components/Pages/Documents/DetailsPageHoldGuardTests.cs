using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using SharedKernel.Blazor;
using SharedKernel.HttpClients;
using SharedKernel.Testing;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class DetailsPageHoldGuardTests : BunitContext
{
    private readonly FakeDocumentsApiClient documentsApiClient = new();
    private readonly GetDocumentDto document = DocumentDetailsTestData.Create(DocumentStatusDto.Finalized, fields: []);

    public DetailsPageHoldGuardTests()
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
    public async Task A_second_placement_is_ignored_while_the_first_is_pending()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new TaskCompletionSource<HttpOutcome<GetDocumentHoldDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        documentsApiClient.PlaceHoldHandler = _ =>
        {
            started.TrySetResult();
            return response.Task;
        };
        var cut = HoldPageActions.Render(this, document.Id);
        await HoldPageActions.FillPlaceForm(cut);
        await cut.Find("#hold-expiry").ChangeAsync(new ChangeEventArgs { Value = "2031-02-03" });
        await cut.Find("form[aria-labelledby='place-hold-title']").SubmitAsync();
        var confirmation = cut.Find("[aria-labelledby='place-hold-confirm-title']").TextContent;
        var confirm = cut.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Confirm placement");

        // Act
        var pending = confirm.ClickAsync();
        await FakeDocumentsApiClient.ReleaseAfter(async () =>
        {
            await started.Task.WaitAsync(ct);
            var repeated = cut.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Confirm placement");
            await repeated.TriggerEventAsync("onclick", new MouseEventArgs());
        }, () => response.TrySetResult(HttpOutcomeMapper.Status<GetDocumentHoldDto>(HttpOutcomeKind.Forbidden, System.Net.HttpStatusCode.Forbidden)));
        await pending;

        // Assert
        confirmation.ShouldNotContain("No expiry", StringComparison.Ordinal);
        var (placedFor, placed) = documentsApiClient.PlacedHolds.ShouldHaveSingleItem();
        placedFor.ShouldBe(document.Id);
        placed.ExpiresAt.ShouldBe(new DateTimeOffset(2031, 2, 3, 0, 0, 0, TimeSpan.Zero));
        cut.Find(".alert-danger").TextContent.ShouldBe("The hold could not be placed.");
    }

    [Fact]
    public async Task A_second_release_is_ignored_while_the_first_is_pending()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var hold = DocumentHoldTestData.Create();
        documentsApiClient.Holds.Add(hold);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new TaskCompletionSource<HttpOutcome<GetDocumentHoldDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        documentsApiClient.ReleaseHoldHandler = _ =>
        {
            started.TrySetResult();
            return response.Task;
        };
        var cut = HoldPageActions.Render(this, document.Id);
        await cut.Find($"button[aria-label='Release hold {hold.Id}']").ClickAsync();
        await cut.Find("#release-reason-code").InputAsync(new ChangeEventArgs { Value = "CLAIM-CLOSED" });

        // Act
        var pending = cut.Find("[role='dialog'] form").SubmitAsync();
        await FakeDocumentsApiClient.ReleaseAfter(async () =>
        {
            await started.Task.WaitAsync(ct);
            await cut.Find("[role='dialog'] form").SubmitAsync();
        }, () => response.TrySetResult(HttpOutcomeMapper.Status<GetDocumentHoldDto>(HttpOutcomeKind.Forbidden, System.Net.HttpStatusCode.Forbidden)));
        await pending;

        // Assert
        documentsApiClient.ReleasedHolds.ShouldHaveSingleItem().HoldId.ShouldBe(hold.Id);
        cut.Find("[role='dialog'] .alert-danger").TextContent.ShouldBe("The hold could not be released.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_pending_release_decision_blocks_the_other_decision(bool approveFirst)
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var hold = DocumentHoldTestData.Create() with
        {
            PendingRelease = new GetDocumentHoldReleaseRequestDto
            {
                ProposedBy = "actor-release",
                ProposedAt = TimeProvider.System.GetUtcNow(),
                ReasonCode = "CLAIM-CLOSED",
                ActiveStaffCount = 2
            }
        };
        documentsApiClient.Holds.Add(hold);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new TaskCompletionSource<HttpOutcome<GetDocumentHoldDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        documentsApiClient.ApproveReleaseHandler = _ =>
        {
            started.TrySetResult();
            return response.Task;
        };
        documentsApiClient.WithdrawReleaseHandler = documentsApiClient.ApproveReleaseHandler;
        var approveLabel = $"button[aria-label='Approve release of hold {hold.Id}']";
        var withdrawLabel = $"button[aria-label='Withdraw release request of hold {hold.Id}']";
        var cut = HoldPageActions.Render(this, document.Id);

        // Act
        var pending = cut.Find(approveFirst ? approveLabel : withdrawLabel).ClickAsync();
        await FakeDocumentsApiClient.ReleaseAfter(async () =>
        {
            await started.Task.WaitAsync(ct);
            await cut.Find(approveLabel).TriggerEventAsync("onclick", new MouseEventArgs());
            await cut.Find(withdrawLabel).TriggerEventAsync("onclick", new MouseEventArgs());
        }, () => response.TrySetResult(HttpOutcomeMapper.Status<GetDocumentHoldDto>(HttpOutcomeKind.Conflict, System.Net.HttpStatusCode.Conflict)));
        await pending;

        // Assert
        documentsApiClient.ApprovedReleases.Count.ShouldBe(approveFirst ? 1 : 0);
        documentsApiClient.WithdrawnReleases.Count.ShouldBe(approveFirst ? 0 : 1);
        cut.Find(".alert-danger").TextContent.ShouldBe(approveFirst
            ? "The release was not approved. Someone else may have decided it, or a different active staff member must approve it. Reload the page to see its current state."
            : "The release request was not withdrawn. Someone else may have approved or withdrawn it. Reload the page to see its current state.");
    }

    [Fact]
    public async Task A_later_page_without_holds_says_so_and_offers_the_way_back()
    {
        // Arrange
        var expiring = DocumentHoldTestData.Create() with
        {
            ExpiresAt = new DateTimeOffset(2031, 4, 5, 0, 0, 0, TimeSpan.Zero)
        };
        documentsApiClient.OverviewHandler = query => new GetDocumentHoldOverviewPageDto
        {
            Items = query.Page == 1 ? [new GetDocumentHoldOverviewItemDto { DocumentId = document.Id, LineageId = document.Id, Hold = expiring }] : [],
            Page = query.Page,
            PageSize = query.PageSize,
            HasMore = query.Page == 1,
            IsLineageRestrained = false
        };
        var cut = HoldPageActions.Render(this, document.Id);
        var firstPage = cut.Find("section[aria-labelledby='document-holds-title']").TextContent;

        // Act
        await cut.Find("button[aria-label='Next holds page']").ClickAsync();

        // Assert
        firstPage.ShouldContain("2031-04-05", StringComparison.Ordinal);
        firstPage.ShouldNotContain("A legal hold restrains this document.", StringComparison.Ordinal);
        cut.Markup.ShouldContain("No holds on this page.", StringComparison.Ordinal);
        cut.Find("nav[aria-label='Document hold pages'] span").TextContent.ShouldBe("Page 2");
        cut.Find("button[aria-label='Previous holds page']").HasAttribute("disabled").ShouldBeFalse();
        cut.Find("button[aria-label='Next holds page']").HasAttribute("disabled").ShouldBeTrue();
    }
}
