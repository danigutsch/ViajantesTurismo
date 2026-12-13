using System.Text.Json;
using SharedKernel.Blazor;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components;
using ViajantesTurismo.Management.Web.Components.Pages.Documents;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[TestScope(TestScope.Component)]
public sealed class DetailsPageTests : BunitContext
{
    private readonly FakeDocumentsApiClient documentsApiClient = new();

    public DetailsPageTests()
    {
        Services.AddUiFailureReporting();
        var authorization = AddAuthorization();
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");
        Services.AddSingleton<IDocumentsApiClient>(documentsApiClient);
        Services.AddSingleton(TimeProvider.System);
        SetRendererInfo(new RendererInfo("Server", true));
    }

    [Fact]
    public void Declares_the_document_details_route()
    {
        // Act
        var route = typeof(Details).GetCustomAttributes(typeof(RouteAttribute), false)
            .OfType<RouteAttribute>()
            .ShouldHaveSingleItem();

        // Assert
        route.Template.ShouldBe("/documents/{Id:guid}");
    }

    [Fact]
    public void Router_matches_the_document_details_route()
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        var navigationManager = this.GetNavigationManager();
        navigationManager.NavigateTo($"/documents/{documentId}");

        // Act
        var cut = Render<Routes>();

        // Assert
        var router = cut.FindComponent<Router>();
        router.Instance.AppAssembly.ShouldBe(typeof(Details).Assembly);
        var details = cut.FindComponent<Details>();
        details.Instance.Id.ShouldBe(documentId);
    }

    [Fact]
    public void Static_router_matches_the_document_details_route()
    {
        // Arrange
        using var staticContext = new BunitContext();
        var authorization = staticContext.AddAuthorization();
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");
        staticContext.Services.AddSingleton<IDocumentsApiClient>(new FakeDocumentsApiClient());
        staticContext.Services.AddSingleton(TimeProvider.System);
        staticContext.Services.AddUiFailureReporting();
        staticContext.SetRendererInfo(new RendererInfo("Static", false));
        var documentId = Guid.CreateVersion7();
        var navigationManager = staticContext.GetNavigationManager();
        navigationManager.NavigateTo($"/documents/{documentId}");

        // Act
        var cut = staticContext.Render<Routes>();

        // Assert
        var details = cut.FindComponent<Details>();
        details.Instance.Id.ShouldBe(documentId);
    }

    [Fact]
    public void Router_does_not_render_document_details_for_an_operator()
    {
        // Arrange
        using var context = new BunitContext();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("operator@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Operator");
        context.Services.AddSingleton<IDocumentsApiClient>(new FakeDocumentsApiClient());
        context.Services.AddSingleton(TimeProvider.System);
        context.Services.AddUiFailureReporting();
        context.SetRendererInfo(new RendererInfo("Server", true));
        var documentId = Guid.CreateVersion7();
        var navigationManager = context.GetNavigationManager();
        navigationManager.NavigateTo($"/documents/{documentId}");

        // Act
        var cut = context.Render<Routes>();

        // Assert
        cut.WaitForAssertion(() =>
        {
            cut.FindComponents<Details>().ShouldBeEmpty();
            cut.Markup.ShouldContain("Not authorized", StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task Review_shows_the_captured_source_and_template_versions()
    {
        // Arrange
        var document = DocumentDetailsTestData.Create(DocumentStatusDto.InReview) with
        {
            TemplateVersion = "2",
            SourceVersion = "E40F3B9DD65A37EE1BD41957F5AE49235E0A2E4B639FED29CDC0B4366EBA7F8D"
        };
        documentsApiClient.AddDocument(document);

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));

        // Assert
        var template = cut.FindAll("dt").ShouldHaveSingleItem(term => term.TextContent == "Template");
        template.NextElementSibling.ShouldNotBeNull().TextContent.ShouldBe($"{document.TemplateId} {document.TemplateVersion}");
        var source = cut.FindAll("dt").ShouldHaveSingleItem(term => term.TextContent == "Source version");
        source.NextElementSibling.ShouldNotBeNull().TextContent.ShouldBe(document.SourceVersion);
    }

    [Theory]
    [InlineData(false, "Back to booking", "/bookings/")]
    [InlineData(true, "Back to tour", "/tours/")]
    public async Task The_back_link_returns_to_the_booking_or_to_the_tour_of_a_tour_document(bool tourDocument, string text, string pathPrefix)
    {
        // Arrange
        var tourId = Guid.CreateVersion7();
        var document = DocumentDetailsTestData.Create(DocumentStatusDto.DraftGenerated);
        document = tourDocument ? document with
        {
            BookingId = null,
            TourId = tourId
        } : document;
        documentsApiClient.AddDocument(document);

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));

        // Assert
        var link = cut.FindAll("a").ShouldHaveSingleItem(anchor => anchor.TextContent == text);
        var expectedId = tourDocument ? tourId : document.BookingId.ShouldNotBeNull();
        link.GetAttribute("href").ShouldBe($"{pathPrefix}{expectedId}");
    }

    [Theory]
    [InlineData(DocumentStatusDto.InReview, 1, "Source data has changed since this revision was generated.", "Approve")]
    [InlineData(DocumentStatusDto.Approved, 2, "The template has changed since this revision was generated.", "Finalize")]
    [InlineData(DocumentStatusDto.InReview, 4, "The source booking or tour is unavailable.", "Approve")]
    public async Task Review_shows_current_freshness_warnings_before_staff_submit(
        DocumentStatusDto status,
        int warnings,
        string expectedWarning,
        string action)
    {
        // Arrange
        var document = DocumentDetailsTestData.Create(status);
        var payload = JsonSerializer.SerializeToNode(document).ShouldNotBeNull().AsObject();
        payload["ReviewFreshnessWarnings"] = warnings;
        var projectedDocument = payload.Deserialize<GetDocumentDto>().ShouldNotBeNull();
        documentsApiClient.AddDocument(projectedDocument);

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));

        // Assert
        var notice = cut.Find("[role='status'][aria-labelledby='document-freshness-heading']");
        notice.TextContent.ShouldContain(expectedWarning, StringComparison.Ordinal);
        cut.FindAll("button").ShouldHaveSingleItem(button => button.TextContent == action).HasAttribute("disabled").ShouldBeFalse();
    }

    [Fact]
    public async Task Finalized_document_shows_only_the_mediated_download_link_and_read_only_fields()
    {
        // Arrange
        var document = new GetDocumentDto
        {
            Id = Guid.CreateVersion7(),
            BookingId = Guid.CreateVersion7(),
            Revision = 2,
            TemplateId = "tour-service-contract",
            TemplateVersion = "1",
            SourceVersion = "SOURCE-VERSION",
            Status = DocumentStatusDto.Finalized,
            Fields =
            [
                new GetDocumentFieldDto
                {
                    FieldId = "greeting",
                    Label = "Greeting",
                    RenderedValue = "Dear customer",
                    IsEditable = true
                }
            ],
            CreatedAt = TimeProvider.System.GetUtcNow().UtcDateTime,
            UpdatedAt = TimeProvider.System.GetUtcNow().UtcDateTime,
            FinalizedAt = TimeProvider.System.GetUtcNow().UtcDateTime,
            HasFinalizedArtifact = true
        };
        documentsApiClient.AddDocument(document);

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));

        // Assert
        cut.FindAll("input").Where(element => element.Closest("section[aria-labelledby='document-holds-title']") is null)
            .ShouldBeEmpty();
        cut.FindAll("label").Where(element => element.Closest("section[aria-labelledby='document-holds-title']") is null)
            .ShouldBeEmpty();
        cut.FindAll("a").ShouldContain(link =>
            link.GetAttribute("href") == $"/documents/{document.Id}/download"
            && link.HasAttribute("download")
            && link.GetAttribute("data-enhance-nav") == "false"
            && link.TextContent.Contains("Download artifact", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Regenerate_navigates_to_the_replacement_revision()
    {
        // Arrange
        var bookingId = Guid.CreateVersion7();
        var original = new GetDocumentDto
        {
            Id = Guid.CreateVersion7(),
            BookingId = bookingId,
            Revision = 1,
            TemplateId = "tour-service-contract",
            TemplateVersion = "1",
            SourceVersion = "SOURCE-VERSION-1",
            Status = DocumentStatusDto.Finalized,
            Fields = [],
            CreatedAt = TimeProvider.System.GetUtcNow().UtcDateTime,
            UpdatedAt = TimeProvider.System.GetUtcNow().UtcDateTime,
            FinalizedAt = TimeProvider.System.GetUtcNow().UtcDateTime,
            HasFinalizedArtifact = true
        };
        var replacement = original with
        {
            Id = Guid.CreateVersion7(),
            Revision = 2,
            SourceVersion = "SOURCE-VERSION-2",
            Status = DocumentStatusDto.DraftGenerated,
            FinalizedAt = null,
            HasFinalizedArtifact = false
        };
        documentsApiClient.AddDocument(original);
        documentsApiClient.AddDocument(replacement);
        documentsApiClient.RegeneratedDocument = replacement;
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, original.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));

        // Act
        await cut.InvokeAsync(() => cut.Find("button").Click());

        // Assert
        var navigationManager = this.GetNavigationManager();
        navigationManager.Uri.ShouldBe($"http://localhost/documents/{replacement.Id}");

        // Act
        await cut.InvokeAsync(() => cut.Find("button").Click());

        // Assert
        documentsApiClient.LastBeginReviewDocumentId.ShouldBe(replacement.Id);

        var otherRevision = replacement with
        {
            Id = Guid.CreateVersion7()
        };
        documentsApiClient.AddDocument(otherRevision);
        cut.Render(parameters => parameters.Add(page => page.Id, otherRevision.Id));

        // Act
        await cut.InvokeAsync(() => cut.Find("button").Click());

        // Assert
        documentsApiClient.LastBeginReviewDocumentId.ShouldBe(otherRevision.Id);
    }

    [Fact]
    public async Task Editable_fields_have_distinct_save_button_accessible_names()
    {
        // Arrange
        var document = new GetDocumentDto
        {
            Id = Guid.CreateVersion7(),
            BookingId = Guid.CreateVersion7(),
            Revision = 1,
            TemplateId = "tour-service-contract",
            TemplateVersion = "1",
            SourceVersion = "SOURCE-VERSION",
            Status = DocumentStatusDto.DraftGenerated,
            Fields =
            [
                new GetDocumentFieldDto
                {
                    FieldId = "greeting",
                    Label = "Greeting",
                    RenderedValue = "Dear customer",
                    IsEditable = true
                },
                new GetDocumentFieldDto
                {
                    FieldId = "trip-note",
                    Label = "Trip note",
                    RenderedValue = "Bring a hat",
                    IsEditable = true
                }
            ],
            CreatedAt = TimeProvider.System.GetUtcNow().UtcDateTime,
            UpdatedAt = TimeProvider.System.GetUtcNow().UtcDateTime,
            HasFinalizedArtifact = false
        };
        documentsApiClient.AddDocument(document);

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));

        // Assert
        cut.Find("button[aria-label='Save Greeting']").ShouldNotBeNull();
        cut.Find("button[aria-label='Save Trip note']").ShouldNotBeNull();
    }

    [Theory]
    [InlineData(DocumentStatusDto.InReview, true, true)]
    [InlineData(DocumentStatusDto.InReview, false, false)]
    [InlineData(DocumentStatusDto.DraftGenerated, true, false)]
    [InlineData(DocumentStatusDto.Approved, true, false)]
    public async Task Manual_review_notice_shows_only_when_required_and_in_review(
        DocumentStatusDto status,
        bool requiresManualReview,
        bool expectsNotice)
    {
        // Arrange
        var document = DocumentDetailsTestData.Create(status, requiresManualReview: requiresManualReview);
        documentsApiClient.AddDocument(document);

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));

        // Assert
        cut.FindAll("[role='status'] #manual-review-heading").Count.ShouldBe(expectsNotice ? 1 : 0);
        cut.FindAll("button").Count(button => button.TextContent.Trim() == "Acknowledge changes").ShouldBe(expectsNotice ? 1 : 0);
        if (expectsNotice)
        {
            cut.Find("#manual-review-reason").TextContent.ShouldContain("source data or the template changed", StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData(DocumentManualReviewReasonsDto.SourceChanged, "The source data changed since the previous revision.")]
    [InlineData(DocumentManualReviewReasonsDto.TemplateChanged, "The template changed since the previous revision.")]
    [InlineData(
        DocumentManualReviewReasonsDto.SourceChanged | DocumentManualReviewReasonsDto.TemplateChanged,
        "The source data and the template changed since the previous revision.")]
    public async Task Manual_review_notice_lists_the_reasons_that_apply(
        DocumentManualReviewReasonsDto reasons,
        string expectedSentence)
    {
        // Arrange
        var document = DocumentDetailsTestData.Create(
            DocumentStatusDto.InReview,
            requiresManualReview: true,
            manualReviewReasons: reasons);
        documentsApiClient.AddDocument(document);

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));

        // Assert
        cut.Find("#manual-review-reason").TextContent.ShouldStartWith(expectedSentence, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Approve_is_disabled_and_explained_while_changes_are_unacknowledged()
    {
        // Arrange
        var document = DocumentDetailsTestData.Create(DocumentStatusDto.InReview, requiresManualReview: true);
        documentsApiClient.AddDocument(document);

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));

        // Assert
        var approve = ManualReviewPageActions.ApproveButton(cut);
        approve.HasAttribute("disabled").ShouldBeTrue();
        approve.GetAttribute("aria-describedby").ShouldBe("manual-review-reason");
    }

    [Fact]
    public async Task Clicking_acknowledge_changes_reloads_the_document_and_enables_approve()
    {
        // Arrange
        var document = DocumentDetailsTestData.Create(DocumentStatusDto.InReview, requiresManualReview: true);
        documentsApiClient.AddDocument(document);
        documentsApiClient.AcknowledgedDocument = document with
        {
            RequiresManualReview = false
        };
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));

        // Act
        await cut.InvokeAsync(() => ManualReviewPageActions.AcknowledgeButton(cut).Click());

        // Assert
        documentsApiClient.AcknowledgedDocumentIds.ShouldBe([document.Id]);
        cut.FindAll("#manual-review-heading").ShouldBeEmpty();
        ManualReviewPageActions.ApproveButton(cut).HasAttribute("disabled").ShouldBeFalse();
    }

    [Theory]
    [InlineData(HttpOutcomeKind.Conflict)]
    [InlineData(HttpOutcomeKind.NotFound)]
    public async Task Acknowledge_failure_is_surfaced_and_keeps_approve_blocked(HttpOutcomeKind failure)
    {
        // Arrange
        var document = DocumentDetailsTestData.Create(DocumentStatusDto.InReview, requiresManualReview: true);
        documentsApiClient.AddDocument(document);
        documentsApiClient.AcknowledgeFailure = failure;
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));

        // Act
        await cut.InvokeAsync(() => ManualReviewPageActions.AcknowledgeButton(cut).Click());

        // Assert
        cut.Find(".alert-danger[role='alert']").TextContent.ShouldContain("The document changes could not be acknowledged.", StringComparison.Ordinal);
        cut.Find("#manual-review-heading").ShouldNotBeNull();
        ManualReviewPageActions.ApproveButton(cut).HasAttribute("disabled").ShouldBeTrue();
    }

    [Theory]
    [InlineData(DocumentStatusDto.DraftGenerated, "Start review", true)]
    [InlineData(DocumentStatusDto.InReview, "Request changes|Approve", true)]
    [InlineData(DocumentStatusDto.ChangesRequested, "Start review", true)]
    [InlineData(DocumentStatusDto.Approved, "Request changes|Finalize", true)]
    [InlineData(DocumentStatusDto.Finalized, "Download artifact|Regenerate|Void", false)]
    [InlineData(DocumentStatusDto.Superseded, "", false)]
    [InlineData(DocumentStatusDto.Voided, "", false)]
    public async Task Actions_and_editability_match_document_status(
        DocumentStatusDto status,
        string expectedActions,
        bool expectsEditableField)
    {
        // Arrange
        ArgumentNullException.ThrowIfNull(expectedActions);
        var document = DocumentDetailsTestData.Create(
            status,
            hasFinalizedArtifact: status == DocumentStatusDto.Finalized);
        documentsApiClient.AddDocument(document);

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));

        // Assert
        var expectedActionNames = expectedActions.Split(
            '|',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var actualActionNames = cut
            .FindAll("[aria-label='Document actions'] button, [aria-label='Document actions'] a")
            .Select(action => action.TextContent.Trim())
            .ToArray();
        actualActionNames.ShouldBeEquivalentTo(expectedActionNames);
        var editableFields = cut.FindAll("input[id^='document-field-']");
        if (expectsEditableField)
        {
            editableFields.ShouldNotBeEmpty();
        }
        else
        {
            editableFields.ShouldBeEmpty();
        }
    }

    [Fact]
    public async Task Saving_an_editable_field_sends_the_value_and_refreshes_the_document()
    {
        // Arrange
        const string reviewedValue = "Reviewed customer greeting";
        var original = DocumentDetailsTestData.Create(DocumentStatusDto.DraftGenerated);
        var updated = original with
        {
            Status = DocumentStatusDto.InReview,
            Fields = [original.Fields[0] with { RenderedValue = reviewedValue }]
        };
        documentsApiClient.AddDocument(original);
        documentsApiClient.UpdatedDocument = updated;
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, original.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("#document-field-greeting"));

        // Act
        await cut.InvokeAsync(() => cut.Find("#document-field-greeting").Change(reviewedValue));
        await cut.InvokeAsync(() => cut.Find("button[aria-label='Save Greeting']").Click());

        // Assert
        documentsApiClient.LastUpdatedDocumentId.ShouldBe(original.Id);
        documentsApiClient.LastUpdatedFieldId.ShouldBe("greeting");
        documentsApiClient.LastUpdatedFieldValue.ShouldBe(reviewedValue);
        cut.FindAll("dd")[0].TextContent.Trim().ShouldBe("InReview");
        cut.Find("#document-field-greeting").GetAttribute("value").ShouldBe(reviewedValue);
    }

    [Fact]
    public async Task Retrying_regeneration_reuses_the_same_idempotency_key()
    {
        // Arrange
        var document = DocumentDetailsTestData.Create(DocumentStatusDto.Finalized, fields: []);
        documentsApiClient.AddDocument(document);
        documentsApiClient.RegenerationOutcome = new HttpOutcome<GetDocumentDto>
        {
            Kind = HttpOutcomeKind.TransportFailure
        };
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));
        var regenerateButton = cut.FindAll("button").ShouldHaveSingleItem(button =>
            button.TextContent.Contains("Regenerate", StringComparison.Ordinal));

        // Act
        await cut.InvokeAsync(() => regenerateButton.Click());
        await cut.InvokeAsync(() => regenerateButton.Click());

        // Assert
        documentsApiClient.RegenerationKeys.Count.ShouldBe(2);
        var key = documentsApiClient.RegenerationKeys[0];
        Guid.TryParseExact(key, "N", out _).ShouldBeTrue();
        documentsApiClient.RegenerationKeys[1].ShouldBe(key);
    }

    [Fact]
    public async Task Regenerating_another_document_starts_a_new_idempotency_key()
    {
        // Arrange
        var original = DocumentDetailsTestData.Create(DocumentStatusDto.Finalized, fields: []);
        var other = original with
        {
            Id = Guid.CreateVersion7()
        };
        documentsApiClient.AddDocument(original);
        documentsApiClient.AddDocument(other);
        documentsApiClient.RegenerationOutcome = new HttpOutcome<GetDocumentDto>
        {
            Kind = HttpOutcomeKind.TransportFailure
        };
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, original.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));

        // Act
        var firstButton = cut.FindAll("button").ShouldHaveSingleItem(button =>
            button.TextContent.Contains("Regenerate", StringComparison.Ordinal));
        await cut.InvokeAsync(() => firstButton.Click());
        cut.Render(parameters => parameters.Add(page => page.Id, other.Id));
        var secondButton = cut.FindAll("button").ShouldHaveSingleItem(button =>
            button.TextContent.Contains("Regenerate", StringComparison.Ordinal));
        await cut.InvokeAsync(() => secondButton.Click());

        // Assert
        documentsApiClient.RegenerationKeys.Count.ShouldBe(2);
        documentsApiClient.RegenerationKeys[1].ShouldNotBe(documentsApiClient.RegenerationKeys[0]);
    }

    [Fact]
    public async Task Finalized_document_without_an_artifact_hides_the_download_link()
    {
        // Arrange
        var document = DocumentDetailsTestData.Create(
            DocumentStatusDto.Finalized,
            hasFinalizedArtifact: false,
            fields: []);
        documentsApiClient.AddDocument(document);

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));

        // Assert
        cut.FindAll($"a[href='/documents/{document.Id}/download']").ShouldBeEmpty();
        cut.FindAll("button").ShouldContain(button =>
            button.TextContent.Contains("Regenerate", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Document_actions_are_exposed_as_a_named_group()
    {
        // Arrange
        var document = DocumentDetailsTestData.Create(DocumentStatusDto.DraftGenerated, fields: []);
        documentsApiClient.AddDocument(document);

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, document.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));

        // Assert
        cut.Find("[role='group'][aria-label='Document actions']").ShouldNotBeNull();
    }

    [Fact]
    public async Task Load_failure_shows_a_retryable_error_instead_of_not_found()
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        documentsApiClient.GetDocumentException = new HttpRequestException("Service unavailable.");

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, documentId));
        await cut.WaitForAssertionAsync(() => cut.Find("[role='alert']"));

        // Assert
        cut.Find("[role='alert']").TextContent.ShouldContain("The document could not be loaded", StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("Document not found.", StringComparison.Ordinal);
        cut.Find("button").TextContent.ShouldContain("Retry", StringComparison.Ordinal);

        documentsApiClient.GetDocumentException = null;
        documentsApiClient.AddDocument(new GetDocumentDto
        {
            Id = documentId,
            BookingId = Guid.CreateVersion7(),
            Revision = 1,
            TemplateId = "tour-service-contract",
            TemplateVersion = "1",
            SourceVersion = "SOURCE-VERSION",
            Status = DocumentStatusDto.DraftGenerated,
            Fields = [],
            CreatedAt = TimeProvider.System.GetUtcNow().UtcDateTime,
            UpdatedAt = TimeProvider.System.GetUtcNow().UtcDateTime,
            HasFinalizedArtifact = false
        });

        // Act
        await cut.InvokeAsync(() => cut.Find("button").Click());

        // Assert
        await cut.WaitForAssertionAsync(() => cut.Find("h1").TextContent.ShouldContain("Document Details", StringComparison.Ordinal));
        cut.FindAll("[role='alert']").ShouldBeEmpty();
    }
}
