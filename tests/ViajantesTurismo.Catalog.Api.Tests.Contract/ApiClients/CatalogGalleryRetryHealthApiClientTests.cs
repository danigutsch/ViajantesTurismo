using System.Net;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using SharedKernel.Testing.Contracts;
using ViajantesTurismo.Catalog.Contracts.Http;

namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

/// <summary>Verifies the Catalog Gallery retry summary HTTP contract and shared read telemetry.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.ContractCategory)]
[TestScope(TestScope.Component)]
public sealed class CatalogGalleryRetryHealthApiClientTests
{
    [Theory]
    [InlineData(0, "null")]
    [InlineData(2, "\"2026-11-25T10:30:00Z\"")]
    public async Task Reads_the_count_and_oldest_due_time_from_the_catalog_operations_route(long count, string timestamp)
    {
        // Arrange
        var body = FormattableString.Invariant($$"""
            {"duePlacementCount":{{count}},"oldestDueAt":{{timestamp}}}
            """);
        using var api = RecordedApi.Replying(body);
        var sut = new CatalogGalleryOperationsApiClient(api.Client);
        DateTimeOffset? expected = count == 0 ? null : new DateTimeOffset(2026, 11, 25, 10, 30, 0, TimeSpan.Zero);

        // Act
        var outcome = await sut.GetRetryHealth(TestContext.Current.CancellationToken);

        // Assert
        var summary = outcome.ShouldSucceed();
        summary.DuePlacementCount.ShouldBe(count);
        summary.OldestDueAt.ShouldBe(expected);
        api.Request.ShouldBe("GET /api/v1/catalog/operations/gallery/retry-health");
    }

    [Theory]
    [InlineData("""{"duePlacementCount":0}""")]
    [InlineData("""{"oldestDueAt":null}""")]
    [InlineData("""{"duePlacementCount":-1,"oldestDueAt":null}""")]
    [InlineData("""{"duePlacementCount":2,"oldestDueAt":null}""")]
    [InlineData("""{"duePlacementCount":0,"oldestDueAt":"2026-11-25T10:30:00Z"}""")]
    public async Task Rejects_missing_or_inconsistent_retry_observations(string body)
    {
        // Arrange
        using var api = RecordedApi.Replying(body);
        var sut = new CatalogGalleryOperationsApiClient(api.Client);

        // Act
        var outcome = await sut.GetRetryHealth(TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldHaveNoValue(HttpOutcomeKind.MalformedBody);
    }

    [Theory]
    [InlineData(false, """{"duePlacementCount":0,"oldestDueAt":null}""", HttpOutcomeKind.Succeeded, "succeeded", null)]
    [InlineData(false, """{"duePlacementCount":2,"oldestDueAt":null}""", HttpOutcomeKind.MalformedBody, "malformed_body",
        "Catalog Gallery response contained invalid retry health metadata.")]
    [InlineData(false, "{", HttpOutcomeKind.MalformedBody, "malformed_body", "HTTP response body was malformed.")]
    [InlineData(true, "11111111-1111-1111-1111-111111111111", HttpOutcomeKind.Succeeded, "succeeded", null)]
    [InlineData(true, "22222222-2222-2222-2222-222222222222", HttpOutcomeKind.MalformedBody, "malformed_body",
        "Catalog Gallery response contained invalid placement metadata.")]
    public async Task Records_the_final_gallery_observation_outcome(
        bool readPlacement, string input, HttpOutcomeKind expected, string expectedTag, string? expectedMessage)
    {
        // Arrange
        var body = readPlacement
            ? CatalogGalleryPlacementJson.Placement("33333333-3333-3333-3333-333333333333", 1, input, acceptedAt: "2026-11-24T09:00:00Z")
            : input;
        var wakeId = new Guid("11111111-1111-1111-1111-111111111111");
        var ct = TestContext.Current.CancellationToken;
        using var recording = new OutcomeActivityRecording();
        using var api = RecordedApi.Replying(body);
        var sut = new CatalogGalleryOperationsApiClient(api.Client);

        // Act
        HttpOutcomeKind kind;
        string? message;
        if (readPlacement)
        {
            var outcome = await sut.ReadByOriginalWake(wakeId, ct);
            (kind, message) = (outcome.Kind, outcome.Message);
        }
        else
        {
            var outcome = await sut.GetRetryHealth(ct);
            (kind, message) = (outcome.Kind, outcome.Message);
        }

        // Assert
        kind.ShouldBe(expected);
        message.ShouldBe(expectedMessage);
        var activity = recording.Stopped.ShouldHaveSingleItem(candidate => candidate.TraceId == recording.Parent.TraceId && candidate.ParentSpanId == recording.Parent.SpanId);
        activity.OperationName.ShouldBe("http_client.outcome");
        var outcomeTag = activity.GetTagItem("sharedkernel.http_client.outcome") as string;
        outcomeTag.ShouldBe(expectedTag);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, HttpOutcomeKind.NotFound)]
    [InlineData(HttpStatusCode.Forbidden, HttpOutcomeKind.Forbidden)]
    [InlineData(HttpStatusCode.ServiceUnavailable, HttpOutcomeKind.UnexpectedStatus)]
    public async Task Retains_HTTP_failure_outcomes_without_an_empty_health_snapshot(HttpStatusCode status, HttpOutcomeKind expected)
    {
        // Arrange
        using var api = RecordedApi.Replying(status);
        var sut = new CatalogGalleryOperationsApiClient(api.Client);

        // Act
        var outcome = await sut.GetRetryHealth(TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldFail(expected, status);
    }

    [Fact]
    public async Task Propagates_caller_cancellation_to_an_active_retry_summary_request()
    {
        // Arrange
        var testCt = TestContext.Current.CancellationToken;
        var requestStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var client = ContractHttpClientTestHelper.CreateClient(async (_, ct) =>
        {
            requestStarted.SetResult();
            return await response.Task.WaitAsync(ct);
        });
        var sut = new CatalogGalleryOperationsApiClient(client);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(testCt);

        // Act
        var pending = sut.GetRetryHealth(cancellation.Token);
        await requestStarted.Task.WaitAsync(testCt);
        await cancellation.CancelAsync();

        // Assert
        Func<Task> complete = () => pending.WaitAsync(testCt);
        var exception = await complete.ShouldThrow<OperationCanceledException>();
        exception.CancellationToken.ShouldBe(cancellation.Token);
    }
}
