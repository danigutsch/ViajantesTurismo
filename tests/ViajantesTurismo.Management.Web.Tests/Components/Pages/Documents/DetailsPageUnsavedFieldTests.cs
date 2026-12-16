using SharedKernel.Blazor;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Documents;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[TestScope(TestScope.Component)]
public sealed class DetailsPageUnsavedFieldTests : BunitContext
{
    private const string DialogSelector = ".confirm-dialog";

    private static readonly GetDocumentFieldDto[] Fields =
    [
        new() { FieldId = "greeting", Label = "Greeting", RenderedValue = "Dear customer", IsEditable = true },
        new() { FieldId = "closing", Label = "Closing", RenderedValue = "Regards", IsEditable = true }
    ];

    private readonly FakeDocumentsApiClient _documents = new();

    public DetailsPageUnsavedFieldTests()
    {
        Services.AddUiFailureReporting();
        var authorization = AddAuthorization();
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");
        Services.AddSingleton<IDocumentsApiClient>(_documents);
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public async Task Saving_one_field_keeps_the_text_typed_in_another()
    {
        // Arrange
        var document = DocumentDetailsTestData.Create(DocumentStatusDto.DraftGenerated, fields: Fields);
        _documents.AddDocument(document);
        _documents.UpdatedDocument = document with
        {
            Fields = [Fields[0] with { RenderedValue = "Hello, as stored" }, Fields[1]]
        };
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("#document-field-closing"));
        await cut.Find("#document-field-greeting").ChangeAsync("Hello");
        await cut.Find("#document-field-closing").ChangeAsync("Typed but not saved");

        // Act
        await cut.Find("button[aria-label='Save Greeting']").ClickAsync(new());

        // Assert
        cut.Find("#document-field-greeting").GetAttribute("value").ShouldBe("Hello, as stored");
        cut.Find("#document-field-closing").GetAttribute("value").ShouldBe("Typed but not saved");
    }

    [Theory]
    [InlineData(DocumentStatusDto.InReview, "Approve")]
    [InlineData(DocumentStatusDto.InReview, "Request changes")]
    [InlineData(DocumentStatusDto.Approved, "Finalize")]
    public async Task A_review_decision_waits_while_staff_keep_editing(DocumentStatusDto status, string decision)
    {
        // Arrange
        var document = DocumentDetailsTestData.Create(status, fields: Fields);
        _documents.AddDocument(document);
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("#document-field-closing"));
        await cut.Find("#document-field-closing").ChangeAsync("Typed but not saved");

        // Act
        await cut.InvokeAsync(() => cut.FindAll("[aria-label='Document actions'] button").First(button => button.TextContent == decision).Click());
        await cut.WaitForAssertionAsync(() => cut.Find(DialogSelector));
        await cut.InvokeAsync(() => cut.FindAll($"{DialogSelector} button").First(button => button.TextContent.Trim() == "Keep editing").Click());

        // Assert
        _documents.ReviewDecisions.ShouldBeEmpty();
        cut.Find("#document-field-closing").GetAttribute("value").ShouldBe("Typed but not saved");
    }

    [Fact]
    public async Task A_review_starts_after_staff_agree_to_discard_typed_text()
    {
        // Arrange
        var document = DocumentDetailsTestData.Create(DocumentStatusDto.DraftGenerated, fields: Fields);
        _documents.AddDocument(document);
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("#document-field-closing"));
        await cut.Find("#document-field-closing").ChangeAsync("Typed but not saved");

        // Act
        await cut.InvokeAsync(() => cut.FindAll("[aria-label='Document actions'] button").First(button => button.TextContent == "Start review").Click());
        await cut.WaitForAssertionAsync(() => cut.Find(DialogSelector));
        await cut.InvokeAsync(() => cut.FindAll($"{DialogSelector} button").First(button => button.TextContent.Trim() == "Discard changes").Click());

        // Assert
        await cut.WaitForAssertionAsync(() => _documents.LastBeginReviewDocumentId.ShouldBe(document.Id));
        cut.Find("#document-field-closing").GetAttribute("value").ShouldBe("Regards");
    }

    [Fact]
    public async Task A_decision_is_dropped_when_another_document_opens_before_staff_answer()
    {
        // Arrange
        var document = DocumentDetailsTestData.Create(DocumentStatusDto.InReview, fields: Fields);
        var other = DocumentDetailsTestData.Create(DocumentStatusDto.InReview, fields: Fields);
        _documents.AddDocument(document);
        _documents.AddDocument(other);
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("#document-field-closing"));
        await cut.Find("#document-field-closing").ChangeAsync("Typed but not saved");
        await cut.InvokeAsync(() => cut.FindAll("[aria-label='Document actions'] button").First(button => button.TextContent == "Approve").Click());
        await cut.WaitForAssertionAsync(() => cut.Find(DialogSelector));

        // Act
        cut.Render(parameters => parameters.Add(page => page.Id, other.Id));
        await cut.InvokeAsync(() => cut.FindAll($"{DialogSelector} button").First(button => button.TextContent.Trim() == "Discard changes").Click());

        // Assert
        _documents.ReviewDecisions.ShouldBeEmpty();
    }
}
