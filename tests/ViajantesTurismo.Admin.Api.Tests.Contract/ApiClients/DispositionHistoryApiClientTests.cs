using System.Net;
using System.Net.Http.Headers;
using System.Text;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using SharedKernel.Testing.Contracts;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

[Trait(TestTraitNames.CategoryName, TestTraitValues.ContractCategory)]
public sealed class DispositionHistoryApiClientTests
{
    private const string Watermark = """
        {"id":"0199f0aa-0000-7000-8000-0000000000a1","completeThrough":"2026-11-30T09:00:00+00:00","recordedBy":"staff-1","recordedAt":"2026-11-30T10:00:00+00:00"}
        """;

    private const string Summary = """
        {"completeThrough":"2026-11-30T09:00:00+00:00","applied":2,"alreadyApplied":1,"alreadyPresent":0,"regenerationRequired":1,
         "kinds":[{"kind":"Finalized","applied":1,"alreadyApplied":0,"regenerationRequired":1}],
         "regenerationLineageIds":["0199f0aa-0000-7000-8000-0000000000b1"]}
        """;

    private static readonly DateTimeOffset Point = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Recording_a_watermark_posts_the_UTC_point_and_reads_the_recorded_watermark()
    {
        // Arrange
        string? request = null;
        string? body = null;
        using var http = ContractHttpClientTestHelper.CreateClient(async (message, ct) =>
        {
            request = $"{message.Method} {message.RequestUri?.PathAndQuery}";
            body = message.Content is null ? null : await message.Content.ReadAsStringAsync(ct);
            return ContractHttpClientTestHelper.JsonResponse(Watermark, HttpStatusCode.OK);
        });
        var client = new DispositionHistoryApiClient(http);

        // Act
        var outcome = await client.RecordWatermark(Point.ToOffset(TimeSpan.FromHours(-3)), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.Value.ShouldNotBeNull().CompleteThrough.ShouldBe(Point);
        request.ShouldBe("POST /api/v1/operations/disposition-history/watermarks");
        body.ShouldBe("""{"completeThrough":"2026-11-30T09:00:00+00:00"}""");
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, HttpOutcomeKind.Conflict)]
    [InlineData(HttpStatusCode.Forbidden, HttpOutcomeKind.Forbidden)]
    [InlineData(HttpStatusCode.UnsupportedMediaType, HttpOutcomeKind.UnexpectedStatus)]
    [InlineData(HttpStatusCode.ServiceUnavailable, HttpOutcomeKind.UnexpectedStatus)]
    public async Task Every_operation_reports_a_refusal_with_its_status(HttpStatusCode status, HttpOutcomeKind expected)
    {
        // Arrange
        using var http = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse("""{"detail":"refused"}""", status));
        var client = new DispositionHistoryApiClient(http);
        var ct = TestContext.Current.CancellationToken;
        using var file = new MemoryStream("{}"u8.ToArray());

        // Act
        var watermark = await client.RecordWatermark(Point, ct);
        var export = await client.Export(null, ct);
        var replay = await client.Replay(Point, file, ct);

        // Assert
        watermark.Kind.ShouldBe(expected);
        watermark.StatusCode.ShouldBe(status);
        export.Kind.ShouldBe(expected);
        export.StatusCode.ShouldBe(status);
        export.Value.ShouldBeNull();
        replay.Kind.ShouldBe(expected);
        replay.StatusCode.ShouldBe(status);
    }

    [Fact]
    public async Task A_validation_problem_names_the_refused_field()
    {
        // Arrange
        using var http = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse(
            """{"title":"One or more validation errors occurred.","status":400,"errors":{"file":["Upload a disposition history export produced by this application."]}}""",
            HttpStatusCode.BadRequest));
        var client = new DispositionHistoryApiClient(http);
        using var file = new MemoryStream("{}"u8.ToArray());

        // Act
        var outcome = await client.Replay(Point, file, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.ValidationProblem);
        outcome.ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["file"]);
    }

    [Theory]
    [InlineData(false, "/api/v1/operations/disposition-history/export")]
    [InlineData(true, "/api/v1/operations/disposition-history/export?since=2026-11-30T09%3A00%3A00.0000000%2B00%3A00")]
    public async Task Export_hands_over_the_attachment_as_a_stream_with_its_server_chosen_name(bool withSince, string expectedPath)
    {
        // Arrange
        const string export = """{"format":"viajantes-turismo.document-disposition-history","formatVersion":2}""";
        string? request = null;
        using var http = ContractHttpClientTestHelper.CreateClient(message =>
        {
            request = $"{message.Method} {message.RequestUri?.PathAndQuery}";
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(export, Encoding.UTF8, "application/json") };
            response.Content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment")
            {
                FileName = "document-disposition-history-20261130T090000Z.json",
            };
            return response;
        });
        var client = new DispositionHistoryApiClient(http);
        var ct = TestContext.Current.CancellationToken;

        // Act
        var outcome = await client.Export(withSince ? Point : null, ct);
        await using var file = outcome.Value.ShouldNotBeNull();
        using var reader = new StreamReader(file.Content);
        var content = await reader.ReadToEndAsync(ct);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        request.ShouldBe($"POST {expectedPath}");
        file.FileName.ShouldBe("document-disposition-history-20261130T090000Z.json");
        content.ShouldBe(export);
    }

    [Theory]
    [InlineData("../../etc/passwd")]
    [InlineData("document-disposition-history-20261130T090000Z.json.exe")]
    [InlineData(null)]
    public async Task Export_replaces_a_missing_or_unexpected_attachment_name(string? upstreamName)
    {
        // Arrange
        using var http = ContractHttpClientTestHelper.CreateClient(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}", Encoding.UTF8, "application/json") };
            if (upstreamName is not null)
            {
                response.Content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment") { FileName = $"\"{upstreamName}\"" };
            }

            return response;
        });
        var client = new DispositionHistoryApiClient(http);

        // Act
        var outcome = await client.Export(null, TestContext.Current.CancellationToken);
        await using var file = outcome.Value.ShouldNotBeNull();

        // Assert
        file.FileName.ShouldBe("document-disposition-history.json");
    }

    [Fact]
    public async Task Export_refuses_a_response_that_is_not_JSON()
    {
        // Arrange
        using var http = ContractHttpClientTestHelper.CreateClient(_ =>
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html></html>", Encoding.UTF8, "text/html") });
        var client = new DispositionHistoryApiClient(http);

        // Act
        var outcome = await client.Export(null, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.UnsupportedContentType);
        outcome.Value.ShouldBeNull();
    }

    [Fact]
    public async Task Export_reports_a_transport_failure_as_an_outcome()
    {
        // Arrange
        using var http = ContractHttpClientTestHelper.CreateClient(_ => throw new HttpRequestException("synthetic transport failure"));
        var client = new DispositionHistoryApiClient(http);

        // Act
        var outcome = await client.Export(null, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.TransportFailure);
    }

    [Fact]
    public async Task Export_reports_a_timeout_as_an_outcome_and_rethrows_the_cancellation_of_its_caller()
    {
        // Arrange
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        using var http = ContractHttpClientTestHelper.CreateClient(_ => throw new TaskCanceledException("synthetic timeout"));
        var client = new DispositionHistoryApiClient(http);

        // Act
        var outcome = await client.Export(null, TestContext.Current.CancellationToken);
        Func<Task> cancelledExport = () => client.Export(null, cancelled.Token);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.TimedOut);
        outcome.Value.ShouldBeNull();
        await cancelledExport.ShouldThrow<OperationCanceledException>();
    }

    [Fact]
    public async Task Replay_streams_the_file_as_JSON_with_the_backup_point_and_reads_the_summary()
    {
        // Arrange
        const string export = """{"format":"viajantes-turismo.document-disposition-history","entries":[]}""";
        string? request = null;
        string? mediaType = null;
        string? body = null;
        using var http = ContractHttpClientTestHelper.CreateClient(async (message, ct) =>
        {
            request = $"{message.Method} {message.RequestUri?.PathAndQuery}";
            var content = message.Content.ShouldNotBeNull();
            mediaType = content.Headers.ContentType?.ToString();
            body = await content.ReadAsStringAsync(ct);
            return ContractHttpClientTestHelper.JsonResponse(Summary, HttpStatusCode.OK);
        });
        var client = new DispositionHistoryApiClient(http);
        using var file = new MemoryStream(Encoding.UTF8.GetBytes(export));

        // Act
        var outcome = await client.Replay(Point, file, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        request.ShouldBe("POST /api/v1/operations/disposition-history/replay?backupPoint=2026-11-30T09%3A00%3A00.0000000%2B00%3A00");
        mediaType.ShouldBe("application/json");
        body.ShouldBe(export);
        var summary = outcome.Value.ShouldNotBeNull();
        summary.Applied.ShouldBe(2);
        summary.Kinds.ShouldHaveSingleItem().Kind.ShouldBe("Finalized");
        summary.RegenerationLineageIds.ShouldBe([Guid.Parse("0199f0aa-0000-7000-8000-0000000000b1")]);
    }

    [Theory]
    [InlineData("""{"completeThrough":"2026-11-30T09:00:00+00:00","applied":1,"alreadyApplied":0,"alreadyPresent":0,"regenerationRequired":0,"kinds":null,"regenerationLineageIds":[]}""")]
    [InlineData("""{"completeThrough":"2026-11-30T09:00:00+00:00","applied":-1,"alreadyApplied":0,"alreadyPresent":0,"regenerationRequired":0,"kinds":[],"regenerationLineageIds":[]}""")]
    [InlineData("""{"completeThrough":"2026-11-30T09:00:00+00:00","applied":1,"alreadyApplied":0,"alreadyPresent":0,"regenerationRequired":0,"kinds":[null],"regenerationLineageIds":[]}""")]
    public async Task Replay_rejects_a_summary_it_cannot_show(string payload)
    {
        // Arrange
        using var http = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse(payload, HttpStatusCode.OK));
        var client = new DispositionHistoryApiClient(http);
        using var file = new MemoryStream("{}"u8.ToArray());

        // Act
        var outcome = await client.Replay(Point, file, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
        outcome.Value.ShouldBeNull();
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, HttpOutcomeKind.ValidationProblem, """{"errors":{"since":["The value is not a valid instant."]}}""")]
    [InlineData(HttpStatusCode.Unauthorized, HttpOutcomeKind.Unauthorized, """{"detail":"refused"}""")]
    [InlineData(HttpStatusCode.NotFound, HttpOutcomeKind.NotFound, """{"detail":"refused"}""")]
    public async Task Export_reports_a_refusal_by_its_status(HttpStatusCode status, HttpOutcomeKind expected, string body)
    {
        // Arrange
        using var http = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse(body, status));
        var client = new DispositionHistoryApiClient(http);

        // Act
        var outcome = await client.Export(null, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(expected);
        outcome.StatusCode.ShouldBe(status);
        outcome.Value.ShouldBeNull();
    }

    [Fact]
    public async Task Export_refuses_a_response_without_a_content_type()
    {
        // Arrange
        using var http = ContractHttpClientTestHelper.CreateClient(_ =>
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent("{}"u8.ToArray()) });
        var client = new DispositionHistoryApiClient(http);

        // Act
        var outcome = await client.Export(null, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.UnsupportedContentType);
        outcome.Value.ShouldBeNull();
    }

    [Fact]
    public async Task Export_takes_the_extended_attachment_name_when_the_server_sends_one()
    {
        // Arrange
        using var http = ContractHttpClientTestHelper.CreateClient(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}", Encoding.UTF8, "application/json") };
            response.Content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment")
            {
                FileNameStar = "document-disposition-history-20261130T090000Z.json",
            };
            return response;
        });
        var client = new DispositionHistoryApiClient(http);

        // Act
        var outcome = await client.Export(null, TestContext.Current.CancellationToken);
        await using var file = outcome.Value.ShouldNotBeNull();

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        file.FileName.ShouldBe("document-disposition-history-20261130T090000Z.json");
    }
}
