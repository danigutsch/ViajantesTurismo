using System.Net;
using Microsoft.AspNetCore.Components;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.RepeatedCreates;

/// <summary>Covers the release-hold dialog when it is sent again after the reply to an earlier attempt was lost.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class HoldReleaseRepeatedCreateTests : BunitContext
{
    private readonly FakeDocumentsApiClient documents = new();
    private readonly GetDocumentDto document = DocumentDetailsTestData.Create(DocumentStatusDto.Finalized, fields: []);
    private readonly GetDocumentHoldDto hold = DocumentHoldTestData.Create();
    private readonly HttpOutcome<GetDocumentHoldDto> alreadyReleased;

    public HoldReleaseRepeatedCreateTests()
    {
        documents.AddDocument(document);
        documents.Holds.Add(hold);
        documents.ReleaseHoldFailure = HttpOutcomeKind.TransportFailure;
        alreadyReleased = new HttpOutcome<GetDocumentHoldDto>
        {
            Kind = HttpOutcomeKind.Conflict,
            StatusCode = HttpStatusCode.Conflict,
            Location = new Uri($"/api/v1/documents/{document.Id}/holds/{hold.Id}", UriKind.Relative),
            Value = DocumentHoldTestData.Create(released: true)
        };
        var authorization = AddAuthorization();
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(new Infrastructure.RecordingUiFailureReporter());
        Services.AddSingleton<IDocumentsApiClient>(documents);
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("Server", true));
    }

    [Fact]
    public async Task A_release_sent_again_with_the_same_reason_is_reported_as_released()
    {
        // Arrange
        var cut = HoldPageActions.Render(this, document.Id);
        await HoldPageActions.RequestRelease(cut, hold.Id);
        documents.ReleaseHoldHandler = _ => Task.FromResult(alreadyReleased);

        // Act
        await cut.Find("[role='dialog'] form").SubmitAsync();

        // Assert
        cut.FindAll("[role='dialog']").ShouldBeEmpty();
        cut.Markup.ShouldContain("released by actor-release with reason CLAIM-CLOSED", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_release_sent_again_with_another_reason_keeps_the_dialog_and_links_to_the_hold()
    {
        // Arrange
        var cut = HoldPageActions.Render(this, document.Id);
        await HoldPageActions.RequestRelease(cut, hold.Id);
        documents.ReleaseHoldHandler = _ => Task.FromResult(alreadyReleased);
        await cut.Find("#release-reason-code").InputAsync(new ChangeEventArgs { Value = "SETTLED" });

        // Act
        await cut.Find("[role='dialog'] form").SubmitAsync();

        // Assert
        var notice = cut.Find("[role='dialog'] [role='alert']");
        notice.TextContent.ShouldContain("An earlier version of this hold release was saved. Your latest changes are not saved.", StringComparison.Ordinal);
        notice.QuerySelector("a").ShouldNotBeNull().GetAttribute("href").ShouldBe($"/documents/{document.Id}#document-holds-title");
        cut.Find("#release-reason-code").GetAttribute("value").ShouldBe("SETTLED");
        cut.Markup.ShouldNotContain("and recorded in the audit trail", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_pending_release_with_the_latest_reason_is_reported_as_requested()
    {
        // Arrange
        var cut = HoldPageActions.Render(this, document.Id);
        await HoldPageActions.RequestRelease(cut, hold.Id);
        await cut.Find("#release-reason-code").InputAsync(new ChangeEventArgs { Value = "SETTLED" });
        var pending = new GetDocumentHoldReleaseRequestDto
        {
            ProposedBy = "actor-release",
            ProposedAt = TimeProvider.System.GetUtcNow(),
            ReasonCode = "SETTLED",
            ActiveStaffCount = 2
        };
        var pendingApproval = alreadyReleased with
        {
            Value = hold with
            {
                PendingRelease = pending
            }
        };
        documents.ReleaseHoldHandler = _ => Task.FromResult(pendingApproval);

        // Act
        await cut.Find("[role='dialog'] form").SubmitAsync();

        // Assert
        cut.FindAll("[role='dialog']").ShouldBeEmpty();
        cut.Markup.ShouldContain("The hold stays in effect until a different active staff member approves it.", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Closing_the_dialog_after_an_earlier_release_shows_the_holds_as_they_are_now()
    {
        // Arrange
        var cut = HoldPageActions.Render(this, document.Id);
        await HoldPageActions.RequestRelease(cut, hold.Id);
        documents.ReleaseHoldHandler = _ => Task.FromResult(alreadyReleased);
        await cut.Find("#release-reason-code").InputAsync(new ChangeEventArgs { Value = "SETTLED" });
        await cut.Find("[role='dialog'] form").SubmitAsync();
        documents.Holds[0] = hold with
        {
            IsRestraining = false,
            ReleasedAt = TimeProvider.System.GetUtcNow(),
            ReleasedBy = "actor-release",
            ReleaseReasonCode = "CLAIM-CLOSED"
        };

        // Act
        await cut.Find("[role='dialog'] button:contains('Cancel')").ClickAsync();

        // Assert
        cut.FindAll("[role='dialog']").ShouldBeEmpty();
        cut.WaitForAssertion(() => cut.Find($"[data-hold-id='{hold.Id}']").TextContent.ShouldContain("released by actor-release", StringComparison.Ordinal));
    }
}
