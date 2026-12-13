using System.Net;
using System.Net.Http.Headers;
using System.Text;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using SharedKernel.Testing.Contracts;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

[Trait(TestTraitNames.CategoryName, TestTraitValues.ContractCategory)]
public sealed class DocumentsApiClientTests
{
    private const string DocumentJson = """
        {
          "id":"11111111-1111-1111-1111-111111111111",
          "bookingId":"22222222-2222-2222-2222-222222222222",
          "revision":1,
          "templateId":"tour-service-contract",
          "templateVersion":"1",
          "sourceVersion":"SOURCE-VERSION",
          "status":0,
          "fields":[{"fieldId":"greeting","label":"Greeting","renderedValue":"Dear customer","isEditable":true}],
          "createdAt":"2026-07-16T09:00:00Z",
          "updatedAt":"2026-07-16T09:00:00Z",
          "hasFinalizedArtifact":false,
          "requiresManualReview":true,
          "manualReviewReasons":3
        }
        """;

    [Fact]
    public async Task Acknowledging_changes_posts_to_the_changes_acknowledged_route_and_reads_the_review_requirement()
    {
        // Arrange
        HttpRequestMessage? captured = null;
        using var httpClient = ContractHttpClientTestHelper.CreateClient(request =>
        {
            captured = request;
            return ContractHttpClientTestHelper.JsonResponse(DocumentJson, HttpStatusCode.OK);
        });
        var sut = new DocumentsApiClient(httpClient);
        var id = Guid.CreateVersion7();

        // Act
        var outcome = await sut.AcknowledgeChanges(id, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.Value.ShouldNotBeNull().RequiresManualReview.ShouldBeTrue();
        outcome.Value.ManualReviewReasons.ShouldBe(
            DocumentManualReviewReasonsDto.SourceChanged | DocumentManualReviewReasonsDto.TemplateChanged);
        var request = captured.ShouldNotBeNull();
        request.Method.ShouldBe(HttpMethod.Post);
        request.RequestUri.ShouldNotBeNull().ToString().ShouldEndWith($"/{id}/changes-acknowledged", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Separate_document_operations_send_their_distinct_caller_owned_keys(bool regenerate)
    {
        // Arrange
        List<string> keys = [];
        var requestsHaveNoBody = true;
        using var httpClient = ContractHttpClientTestHelper.CreateClient(request =>
        {
            keys.Add(request.Headers.TryGetValues("Idempotency-Key", out var values) ? values.ShouldHaveSingleItem() : string.Empty);
            requestsHaveNoBody &= request.Content is null;
            return ContractHttpClientTestHelper.JsonResponse(DocumentJson, regenerate ? HttpStatusCode.OK : HttpStatusCode.Created);
        });
        var sut = new DocumentsApiClient(httpClient);
        var id = Guid.CreateVersion7();
        var firstKey = Guid.CreateVersion7().ToString("N");
        var secondKey = Guid.CreateVersion7().ToString("N");

        // Act
        var first = regenerate
            ? await sut.Regenerate(id, firstKey, TestContext.Current.CancellationToken)
            : await sut.GenerateContractDraft(id, firstKey, TestContext.Current.CancellationToken);
        var second = regenerate
            ? await sut.Regenerate(id, secondKey, TestContext.Current.CancellationToken)
            : await sut.GenerateContractDraft(id, secondKey, TestContext.Current.CancellationToken);

        // Assert
        first.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        second.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        keys.Count.ShouldBe(2);
        keys[0].ShouldBe(firstKey);
        keys[1].ShouldBe(secondKey);
        requestsHaveNoBody.ShouldBeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Caller_provided_key_is_preserved_when_the_same_command_is_retried(bool regenerate)
    {
        // Arrange
        const string key = "stable-document-command-key";
        List<string> keys = [];
        var requestsHaveNoBody = true;
        using var httpClient = ContractHttpClientTestHelper.CreateClient(request =>
        {
            keys.Add(request.Headers.TryGetValues("Idempotency-Key", out var values) ? values.ShouldHaveSingleItem() : string.Empty);
            requestsHaveNoBody &= request.Content is null;
            return ContractHttpClientTestHelper.JsonResponse(DocumentJson, regenerate ? HttpStatusCode.OK : HttpStatusCode.Created);
        });
        var sut = new DocumentsApiClient(httpClient);
        var id = Guid.CreateVersion7();

        // Act
        var first = regenerate
            ? await sut.Regenerate(id, key, TestContext.Current.CancellationToken)
            : await sut.GenerateContractDraft(id, key, TestContext.Current.CancellationToken);
        var second = regenerate
            ? await sut.Regenerate(id, key, TestContext.Current.CancellationToken)
            : await sut.GenerateContractDraft(id, key, TestContext.Current.CancellationToken);

        // Assert
        first.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        second.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        keys.ShouldBeEquivalentTo(key, key);
        requestsHaveNoBody.ShouldBeTrue();
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(false, "")]
    [InlineData(false, " ")]
    [InlineData(true, null)]
    [InlineData(true, "")]
    [InlineData(true, " ")]
    public async Task Caller_provided_key_must_not_be_blank(bool regenerate, string? key)
    {
        // Arrange
        using var httpClient = ContractHttpClientTestHelper.CreateClient(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var sut = new DocumentsApiClient(httpClient);
        var id = Guid.CreateVersion7();
        Func<Task> action = async () => _ = regenerate
            ? await sut.Regenerate(id, key!, TestContext.Current.CancellationToken)
            : await sut.GenerateContractDraft(id, key!, TestContext.Current.CancellationToken);

        // Act
        var exception = await action.ShouldThrowAssignableTo<ArgumentException>();

        // Assert
        exception.ParamName.ShouldBe("idempotencyKey");
    }

    [Theory]
    [InlineData(",\"requiresRegeneration\":true", true)]
    [InlineData(",\"requiresRegeneration\":false", false)]
    [InlineData("", false)]
    public async Task Reading_a_document_reports_whether_it_must_be_regenerated(string regenerationMember, bool expected)
    {
        // Arrange
        var json = DocumentJson.Replace("\"manualReviewReasons\":3", $"\"manualReviewReasons\":3{regenerationMember}", StringComparison.Ordinal);
        using var httpClient = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse(json));
        var sut = new DocumentsApiClient(httpClient);

        // Act
        var outcome = await sut.GetDocumentById(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.Value.ShouldNotBeNull().RequiresRegeneration.ShouldBe(expected);
    }

    [Fact]
    public async Task Non_creation_document_commands_do_not_send_an_idempotency_key()
    {
        // Arrange
        var hasIdempotencyKey = false;
        using var httpClient = ContractHttpClientTestHelper.CreateClient(request =>
        {
            hasIdempotencyKey = request.Headers.Contains("Idempotency-Key");
            return ContractHttpClientTestHelper.JsonResponse(DocumentJson);
        });
        var sut = new DocumentsApiClient(httpClient);

        // Act
        var outcome = await sut.BeginReview(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        hasIdempotencyKey.ShouldBeFalse();
    }

    [Fact]
    public async Task GetDocumentById_returns_not_found_outcome()
    {
        // Arrange
        using var httpClient = ContractHttpClientTestHelper.CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var sut = new DocumentsApiClient(httpClient);

        // Act
        var outcome = await sut.GetDocumentById(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.NotFound);
        outcome.Value.ShouldBeNull();
    }

    [Fact]
    public async Task GetDocumentById_requests_the_document_endpoint_and_returns_the_document()
    {
        // Arrange
        var requestPath = string.Empty;
        var documentId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        using var httpClient = ContractHttpClientTestHelper.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            return ContractHttpClientTestHelper.JsonResponse(DocumentJson);
        });
        var sut = new DocumentsApiClient(httpClient);

        // Act
        var outcome = await sut.GetDocumentById(documentId, TestContext.Current.CancellationToken);

        // Assert
        var documentDto = outcome.Value.ShouldNotBeNull();
        requestPath.ShouldBe("/api/v1/documents/11111111-1111-1111-1111-111111111111");
        documentDto.TemplateId.ShouldBe("tour-service-contract");
    }

    [Fact]
    public async Task DownloadFinalizedArtifact_returns_HTML_bytes_without_a_storage_URL()
    {
        // Arrange
        var requestPath = string.Empty;
        var documentId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        using var httpClient = ContractHttpClientTestHelper.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            var content = new StringContent("<html><body>contract</body></html>", Encoding.UTF8, "text/html");
            content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment")
            {
                FileNameStar = "11111111-1111-1111-1111-111111111111.html"
            };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });
        var sut = new DocumentsApiClient(httpClient);

        // Act
        var artifact = await sut.DownloadFinalizedArtifact(documentId, TestContext.Current.CancellationToken);

        // Assert
        var downloadedArtifact = artifact.ShouldNotBeNull();
        requestPath.ShouldBe("/api/v1/documents/11111111-1111-1111-1111-111111111111/download");
        downloadedArtifact.FileName.ShouldBe("11111111-1111-1111-1111-111111111111.html");
        Encoding.UTF8.GetString(downloadedArtifact.Content.Span).ShouldBe("<html><body>contract</body></html>");
    }

    [Fact]
    public async Task DownloadFinalizedArtifact_returns_null_when_the_artifact_is_missing()
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        using var httpClient = ContractHttpClientTestHelper.CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var sut = new DocumentsApiClient(httpClient);

        // Act
        var artifact = await sut.DownloadFinalizedArtifact(documentId, TestContext.Current.CancellationToken);

        // Assert
        artifact.ShouldBeNull();
    }

    [Fact]
    public async Task DownloadFinalizedArtifact_rejects_a_non_HTML_response()
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        using var httpClient = ContractHttpClientTestHelper.CreateClient(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("not html", Encoding.UTF8, "application/json")
            });
        var sut = new DocumentsApiClient(httpClient);
        Func<Task> download = async () => await sut.DownloadFinalizedArtifact(documentId, TestContext.Current.CancellationToken);

        // Act
        var exception = await download.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("The document artifact response must be HTML.");
    }

    [Fact]
    public async Task DownloadFinalizedArtifact_times_out_while_reading_a_stalled_validation_body()
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        using var responseBody = new BlockingReadStream();
        using var httpClient = ContractHttpClientTestHelper.CreateClient(_ =>
            new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StreamContent(responseBody)
                {
                    Headers = { ContentType = new MediaTypeHeaderValue("application/problem+json") }
                }
            });
        httpClient.Timeout = TimeSpan.FromMilliseconds(100);
        var sut = new DocumentsApiClient(httpClient);
        Func<Task> download = async () => await sut.DownloadFinalizedArtifact(documentId, TestContext.Current.CancellationToken);

        // Act
        await download.ShouldThrowAssignableTo<OperationCanceledException>();

        // Assert
        responseBody.ReadStarted.IsCompletedSuccessfully.ShouldBeTrue();
        responseBody.IsDisposed.ShouldBeTrue();
    }

    [Fact]
    public async Task DownloadFinalizedArtifact_preserves_caller_cancellation_while_reading_validation()
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var responseBody = new BlockingReadStream(cts.Cancel);
        using var httpClient = ContractHttpClientTestHelper.CreateClient(_ =>
            new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StreamContent(responseBody)
                {
                    Headers = { ContentType = new MediaTypeHeaderValue("application/problem+json") }
                }
            });
        httpClient.Timeout = TimeSpan.FromMinutes(1);
        var sut = new DocumentsApiClient(httpClient);
        Func<Task> download = async () => await sut.DownloadFinalizedArtifact(documentId, cts.Token);

        // Act
        var exception = await download.ShouldThrowAssignableTo<OperationCanceledException>();

        // Assert
        exception.CancellationToken.ShouldBe(cts.Token);
        responseBody.ReadStarted.IsCompletedSuccessfully.ShouldBeTrue();
        responseBody.IsDisposed.ShouldBeTrue();
    }

    [Theory]
    [InlineData("RequestChanges", "changes-requested")]
    [InlineData("Approve", "approve")]
    [InlineData("Finalize", "finalize")]
    [InlineData("Void", "void")]
    public async Task Each_review_command_posts_without_a_body_to_its_route_and_reads_the_document(string command, string expectedRoute)
    {
        // Arrange
        var request = string.Empty;
        var hasBody = true;
        var documentId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        using var httpClient = ContractHttpClientTestHelper.CreateClient(message =>
        {
            request = $"{message.Method} {message.RequestUri?.PathAndQuery}";
            hasBody = message.Content is not null;
            return ContractHttpClientTestHelper.JsonResponse(DocumentJson);
        });
        var sut = new DocumentsApiClient(httpClient);
        var ct = TestContext.Current.CancellationToken;

        // Act
        var outcome = command switch
        {
            "RequestChanges" => await sut.RequestChanges(documentId, ct),
            "Approve" => await sut.Approve(documentId, ct),
            "Finalize" => await sut.Finalize(documentId, ct),
            _ => await sut.Void(documentId, ct),
        };

        // Assert
        request.ShouldBe($"POST /api/v1/documents/{documentId}/{expectedRoute}");
        hasBody.ShouldBeFalse();
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.Value.ShouldNotBeNull().Id.ShouldBe(documentId);
    }

    [Fact]
    public async Task Updating_a_field_patches_the_escaped_field_route_with_the_new_value()
    {
        // Arrange
        var request = string.Empty;
        string? body = null;
        var documentId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        using var httpClient = ContractHttpClientTestHelper.CreateClient(async (message, ct) =>
        {
            request = $"{message.Method} {message.RequestUri?.PathAndQuery}";
            body = message.Content is null ? null : await message.Content.ReadAsStringAsync(ct);
            return ContractHttpClientTestHelper.JsonResponse(DocumentJson);
        });
        var sut = new DocumentsApiClient(httpClient);

        // Act
        var outcome = await sut.UpdateField(
            documentId, "greeting/line 1", new UpdateDocumentFieldDto { Value = "Dear Ada" }, TestContext.Current.CancellationToken);

        // Assert
        request.ShouldBe($"PATCH /api/v1/documents/{documentId}/fields/greeting%2Fline%201");
        body.ShouldBe("""{"value":"Dear Ada"}""");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.Value.ShouldNotBeNull().Fields.ShouldHaveSingleItem().FieldId.ShouldBe("greeting");
    }

    [Fact]
    public async Task Updating_a_field_names_the_refused_value_of_a_validation_problem()
    {
        // Arrange
        using var httpClient = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse(
            """{"errors":{"Value":["The value is too long."]}}""",
            HttpStatusCode.BadRequest));
        var sut = new DocumentsApiClient(httpClient);

        // Act
        var outcome = await sut.UpdateField(
            Guid.CreateVersion7(), "greeting", new UpdateDocumentFieldDto { Value = "Dear Ada" }, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.ValidationProblem);
        outcome.ValidationErrors.ShouldNotBeNull()["Value"].ShouldHaveSingleItem().ShouldBe("The value is too long.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Updating_a_field_requires_a_field_ID(string? fieldId)
    {
        // Arrange
        var requestCount = 0;
        using var httpClient = ContractHttpClientTestHelper.CreateClient(_ =>
        {
            requestCount++;
            return ContractHttpClientTestHelper.JsonResponse(DocumentJson);
        });
        var sut = new DocumentsApiClient(httpClient);
        Func<Task> update = async () => await sut.UpdateField(
            Guid.CreateVersion7(), fieldId!, new UpdateDocumentFieldDto { Value = "Dear Ada" }, TestContext.Current.CancellationToken);

        // Act
        _ = await update.ShouldThrowAssignableTo<ArgumentException>();

        // Assert
        requestCount.ShouldBe(0);
    }

    [Theory]
    [InlineData(true, "\"contract.html\"", "contract.html")]
    [InlineData(true, null, "11111111111111111111111111111111.html")]
    [InlineData(false, null, "11111111111111111111111111111111.html")]
    public async Task DownloadFinalizedArtifact_without_a_client_timeout_names_the_file_from_the_plain_name_or_the_document_ID(
        bool hasDisposition, string? upstreamName, string expectedName)
    {
        // Arrange
        var documentId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        using var httpClient = ContractHttpClientTestHelper.CreateClient(_ =>
        {
            var content = new StringContent("<html></html>", Encoding.UTF8, "text/html");
            if (hasDisposition)
            {
                content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment") { FileName = upstreamName };
            }

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });
        httpClient.Timeout = Timeout.InfiniteTimeSpan;
        var sut = new DocumentsApiClient(httpClient);

        // Act
        var artifact = await sut.DownloadFinalizedArtifact(documentId, TestContext.Current.CancellationToken);

        // Assert
        var downloadedArtifact = artifact.ShouldNotBeNull();
        downloadedArtifact.FileName.ShouldBe(expectedName);
        Encoding.UTF8.GetString(downloadedArtifact.Content.Span).ShouldBe("<html></html>");
    }

    [Fact]
    public async Task DownloadFinalizedArtifact_rejects_a_response_without_a_content_type()
    {
        // Arrange
        using var httpClient = ContractHttpClientTestHelper.CreateClient(_ =>
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent("<html></html>"u8.ToArray()) });
        var sut = new DocumentsApiClient(httpClient);
        Func<Task> download = async () => await sut.DownloadFinalizedArtifact(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Act
        var exception = await download.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("The document artifact response must be HTML.");
    }

    [Fact]
    public async Task ListForBooking_requests_the_documents_of_the_booking_and_returns_their_summaries()
    {
        // Arrange
        var requestPath = string.Empty;
        using var httpClient = ContractHttpClientTestHelper.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            return ContractHttpClientTestHelper.JsonResponse(
                """[{"id":"22222222-2222-2222-2222-222222222222","type":2,"revision":3,"status":4,"updatedAt":"2026-07-11T00:00:00Z"}]""");
        });
        var sut = new DocumentsApiClient(httpClient);

        // Act
        var outcome = await sut.ListForBooking(Guid.Parse("11111111-1111-1111-1111-111111111111"), TestContext.Current.CancellationToken);

        // Assert
        requestPath.ShouldBe("/api/v1/documents/bookings/11111111-1111-1111-1111-111111111111");
        var summary = outcome.Value.ShouldNotBeNull().ShouldHaveSingleItem();
        summary.Id.ShouldBe(Guid.Parse("22222222-2222-2222-2222-222222222222"));
        summary.Type.ShouldBe(DocumentTypeDto.PartnerBriefing);
        summary.Revision.ShouldBe(3);
        summary.Status.ShouldBe(DocumentStatusDto.Finalized);
    }

}
