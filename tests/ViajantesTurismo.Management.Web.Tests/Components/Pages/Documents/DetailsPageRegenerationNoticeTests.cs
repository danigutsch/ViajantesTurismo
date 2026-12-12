using Microsoft.AspNetCore.Components;
using SharedKernel.Blazor;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Documents;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[TestScope(TestScope.Component)]
public sealed class DetailsPageRegenerationNoticeTests : BunitContext
{
    private readonly FakeDocumentsApiClient documentsApiClient = new();

    public DetailsPageRegenerationNoticeTests()
    {
        Services.AddUiFailureReporting();
        var authorization = AddAuthorization();
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");
        Services.AddSingleton<IDocumentsApiClient>(documentsApiClient);
        SetRendererInfo(new RendererInfo("Server", true));
    }

    [Theory]
    [InlineData(DocumentStatusDto.Approved, true)]
    [InlineData(DocumentStatusDto.InReview, true)]
    [InlineData(DocumentStatusDto.Superseded, true)]
    [InlineData(DocumentStatusDto.Approved, false)]
    public async Task The_regeneration_notice_is_a_labelled_status_region_with_the_regenerate_action_only_when_required(
        DocumentStatusDto status, bool requiresRegeneration)
    {
        // Arrange
        var document = DocumentDetailsTestData.Create(status, requiresRegeneration: requiresRegeneration);
        documentsApiClient.AddDocument(document);

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));

        // Assert
        var notices = cut.FindAll(RegenerationNoticePageActions.Notice);
        notices.Count.ShouldBe(requiresRegeneration ? 1 : 0);
        cut.FindAll("button").Count(button => button.TextContent.Trim() == "Regenerate document").ShouldBe(requiresRegeneration ? 1 : 0);
        if (requiresRegeneration)
        {
            var notice = notices.ShouldHaveSingleItem();
            notice.QuerySelector("h2#regeneration-required-heading").ShouldNotBeNull().TextContent.ShouldBe("Regeneration required");
            cut.Find("#regeneration-required-reason").TextContent.ShouldContain("could not reproduce the finalized document", StringComparison.Ordinal);
            var regenerate = RegenerationNoticePageActions.RegenerateButton(cut);
            regenerate.GetAttribute("type").ShouldBe("button");
            regenerate.GetAttribute("aria-describedby").ShouldBe("regeneration-required-reason");
        }
    }

    [Fact]
    public async Task Finalize_is_disabled_and_explained_while_regeneration_is_required()
    {
        // Arrange
        var document = DocumentDetailsTestData.Create(DocumentStatusDto.Approved, requiresRegeneration: true);
        documentsApiClient.AddDocument(document);

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));

        // Assert
        var finalize = RegenerationNoticePageActions.FinalizeButton(cut);
        finalize.HasAttribute("disabled").ShouldBeTrue();
        finalize.GetAttribute("aria-describedby").ShouldBe("regeneration-required-reason");
    }

    [Fact]
    public async Task Finalize_stays_available_when_no_regeneration_is_required()
    {
        // Arrange
        var document = DocumentDetailsTestData.Create(DocumentStatusDto.Approved);
        documentsApiClient.AddDocument(document);

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));

        // Assert
        var finalize = RegenerationNoticePageActions.FinalizeButton(cut);
        finalize.HasAttribute("disabled").ShouldBeFalse();
        finalize.HasAttribute("aria-describedby").ShouldBeFalse();
    }

    [Fact]
    public async Task The_regenerate_action_of_the_notice_creates_the_new_revision_and_opens_it_without_the_notice()
    {
        // Arrange
        var lost = DocumentDetailsTestData.Create(DocumentStatusDto.Approved, requiresRegeneration: true);
        var replacement = lost with
        {
            Id = Guid.CreateVersion7(),
            Revision = 2,
            Status = DocumentStatusDto.DraftGenerated,
            RequiresRegeneration = false
        };
        documentsApiClient.AddDocument(lost);
        documentsApiClient.AddDocument(replacement);
        documentsApiClient.RegeneratedDocument = replacement;
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, lost.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));

        // Act
        await cut.InvokeAsync(() => RegenerationNoticePageActions.RegenerateButton(cut).Click());

        // Assert
        documentsApiClient.RegenerationKeys.ShouldHaveSingleItem();
        this.GetNavigationManager().Uri.ShouldBe($"http://localhost/documents/{replacement.Id}");
        cut.FindAll(RegenerationNoticePageActions.Notice).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_failed_regeneration_is_surfaced_and_keeps_the_notice()
    {
        // Arrange
        var document = DocumentDetailsTestData.Create(DocumentStatusDto.Approved, requiresRegeneration: true);
        documentsApiClient.AddDocument(document);
        documentsApiClient.RegenerationOutcome = new HttpOutcome<GetDocumentDto> { Kind = HttpOutcomeKind.Conflict };
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));

        // Act
        await cut.InvokeAsync(() => RegenerationNoticePageActions.RegenerateButton(cut).Click());

        // Assert
        cut.Find(".alert-danger[role='alert']").TextContent.ShouldContain("The document could not be regenerated.", StringComparison.Ordinal);
        cut.FindAll(RegenerationNoticePageActions.Notice).ShouldHaveSingleItem();
        RegenerationNoticePageActions.FinalizeButton(cut).HasAttribute("disabled").ShouldBeTrue();
    }
}
