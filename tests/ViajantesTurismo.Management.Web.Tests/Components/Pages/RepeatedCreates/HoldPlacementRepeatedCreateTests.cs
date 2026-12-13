using System.Net;
using Microsoft.AspNetCore.Components;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.RepeatedCreates;

/// <summary>Covers the place-hold form when it is sent again after the reply to an earlier attempt was lost.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class HoldPlacementRepeatedCreateTests : BunitContext
{
    private readonly FakeDocumentsApiClient documents = new();
    private readonly GetDocumentDto document = DocumentDetailsTestData.Create(DocumentStatusDto.Finalized, fields: []);

    public HoldPlacementRepeatedCreateTests()
    {
        documents.AddDocument(document);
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
    public async Task A_placement_sent_again_with_the_same_values_is_reported_as_placed()
    {
        // Arrange
        var cut = HoldPageActions.Render(this, document.Id);
        await HoldPageActions.FillPlaceForm(cut);
        await HoldPageActions.LosePlacementReply(cut, documents, document.Id);

        // Act
        await cut.Find("button:contains('Confirm placement')").ClickAsync();

        // Assert
        var holdId = documents.PlacedHolds[0].Dto.Id;
        documents.PlacedHolds.Select(placed => placed.Dto.Id).ShouldBe([holdId, holdId]);
        cut.Find(".alert-success").TextContent.ShouldContain($"Hold {holdId} placed by actor-place", StringComparison.Ordinal);
        cut.Find($"[data-hold-id='{holdId}']").ShouldNotBeNull();
        cut.Markup.ShouldNotContain("value=\"PURPOSE-9\"", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_placement_sent_again_with_other_values_keeps_them_and_shows_the_existing_hold()
    {
        // Arrange
        var cut = HoldPageActions.Render(this, document.Id);
        await HoldPageActions.FillPlaceForm(cut);
        await HoldPageActions.LosePlacementReply(cut, documents, document.Id);
        await cut.Find("button:contains('Back to edit')").ClickAsync();
        await cut.Find("#hold-purpose").ChangeAsync(new ChangeEventArgs { Value = "PURPOSE-10" });
        await cut.Find("form[aria-labelledby='place-hold-title']").SubmitAsync();

        // Act
        await cut.Find("button:contains('Confirm placement')").ClickAsync();

        // Assert
        var holdId = documents.PlacedHolds[0].Dto.Id;
        documents.PlacedHolds.Select(placed => placed.Dto.Id).ShouldBe([holdId, holdId]);
        var notice = cut.Find(".alert-danger[role='alert']");
        notice.TextContent.ShouldContain("An earlier version of this hold was saved. Your latest changes are not saved.", StringComparison.Ordinal);
        notice.QuerySelector("a").ShouldNotBeNull().GetAttribute("href").ShouldBe($"/documents/{document.Id}#document-holds-title");
        cut.Find($"[data-hold-id='{holdId}']").TextContent.ShouldContain("PURPOSE-9", StringComparison.Ordinal);
        cut.Find("section[aria-labelledby='place-hold-confirm-title']").TextContent.ShouldContain("PURPOSE-10", StringComparison.Ordinal);
        cut.FindAll(".alert-success").ShouldBeEmpty();
    }

    [Fact]
    public async Task The_form_after_a_placed_hold_has_a_new_identifier()
    {
        // Arrange
        var cut = HoldPageActions.Render(this, document.Id);

        // Act
        await HoldPageActions.PlaceHold(cut);
        await HoldPageActions.PlaceHold(cut);

        // Assert
        documents.PlacedHolds.Count.ShouldBe(2);
        documents.PlacedHolds[1].Dto.Id.ShouldNotBe(documents.PlacedHolds[0].Dto.Id);
        documents.Holds.Count.ShouldBe(2);
    }

    [Fact]
    public async Task A_refused_placement_that_is_no_repeat_says_that_the_hold_was_not_placed()
    {
        // Arrange
        documents.PlaceHoldHandler = _ => Task.FromResult(HttpOutcomeMapper.Status<GetDocumentHoldDto>(HttpOutcomeKind.Conflict, HttpStatusCode.Conflict));
        var cut = HoldPageActions.Render(this, document.Id);

        // Act
        await HoldPageActions.PlaceHold(cut);

        // Assert
        cut.Find(".alert-danger[role='alert']").TextContent.ShouldContain("The hold could not be placed.", StringComparison.Ordinal);
        cut.Find("section[aria-labelledby='place-hold-confirm-title']").TextContent.ShouldContain("PURPOSE-9", StringComparison.Ordinal);
    }
}
