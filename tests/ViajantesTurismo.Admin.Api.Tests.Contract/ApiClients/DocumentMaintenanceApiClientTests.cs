using System.Net;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using SharedKernel.Testing.Contracts;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

[Trait(TestTraitNames.CategoryName, TestTraitValues.ContractCategory)]
public sealed class DocumentMaintenanceApiClientTests
{
    [Theory]
    [InlineData("{}")]
    [InlineData("""{"draftRuns":[],"auditRuns":[],"idempotencyRuns":[],"schedules":null}""")]
    [InlineData("""{"draftRuns":null,"auditRuns":[],"idempotencyRuns":[],"schedules":[]}""")]
    [InlineData("""{"draftRuns":[],"auditRuns":[],"idempotencyRuns":[],"schedules":[null]}""")]
    public async Task History_rejects_missing_or_null_collections_and_entries_in_a_success_response(string payload)
    {
        // Arrange
        using var http = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse(payload, HttpStatusCode.OK));
        var client = new DocumentMaintenanceApiClient(http);

        // Act
        var outcome = await client.Read(TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldFail(HttpOutcomeKind.MalformedBody, HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("""{"runs":null}""")]
    [InlineData("""{"runs":[null]}""")]
    public async Task Batch_timeline_rejects_null_runs_in_a_success_response(string payload)
    {
        // Arrange
        using var http = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse(payload, HttpStatusCode.OK));
        var client = new DocumentMaintenanceApiClient(http);

        // Act
        var outcome = await client.Read(DocumentMaintenanceJob.Drafts, before: null, TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldFail(HttpOutcomeKind.MalformedBody, HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"executions":null,"next":null}""")]
    [InlineData("""{"executions":[null],"next":null}""")]
    public async Task Executions_rejects_missing_or_null_collections_and_entries_in_a_success_response(string payload)
    {
        // Arrange
        using var http = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse(payload, HttpStatusCode.OK));
        var client = new DocumentMaintenanceApiClient(http);

        // Act
        var outcome = await client.ReadExecutions(DocumentMaintenanceJob.Drafts, before: null, TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldFail(HttpOutcomeKind.MalformedBody, HttpStatusCode.OK);
    }

    [Fact]
    public async Task History_accepts_empty_batches_and_an_unregistered_schedule_with_optional_values_absent()
    {
        // Arrange
        const string payload = """
            {"draftRuns":[],"auditRuns":[],"idempotencyRuns":[],"schedules":[{"job":"Drafts","isPaused":null}]}
            """;
        using var http = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse(payload, HttpStatusCode.OK));
        var client = new DocumentMaintenanceApiClient(http);

        // Act
        var outcome = await client.Read(TestContext.Current.CancellationToken);

        // Assert
        var history = outcome.ShouldSucceed();
        history.DraftRuns.ShouldBeEmpty();
        history.AuditRuns.ShouldBeEmpty();
        history.IdempotencyRuns.ShouldBeEmpty();
        history.Schedules.ShouldHaveSingleItem().IsPaused.ShouldBeNull();
    }

    [Theory]
    [InlineData(DocumentMaintenanceJob.Drafts, "drafts")]
    [InlineData(DocumentMaintenanceJob.Audit, "audit")]
    [InlineData(DocumentMaintenanceJob.Idempotency, "idempotency")]
    public async Task An_older_timeline_page_is_read_from_the_route_of_its_job_before_the_given_run(DocumentMaintenanceJob job, string expectedJobPath)
    {
        // Arrange
        var runId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var before = new DocumentMaintenanceRunCursorDto(new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero), runId);
        using var api = RecordedApi.Replying("""{"runs":[]}""", HttpStatusCode.OK);
        var client = new DocumentMaintenanceApiClient(api.Client);

        // Act
        var outcome = await client.Read(job, before, TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe(
            $"GET /api/v1/operations/document-maintenance/{expectedJobPath}?beforeOccurredAt=2026-12-09T09%3A00%3A00.0000000%2B00%3A00&beforeRunId={runId:D}");
        var timeline = outcome.ShouldSucceed();
        timeline.Runs.ShouldBeEmpty();
        timeline.Next.ShouldBeNull();
    }

    [Theory]
    [InlineData(DocumentMaintenanceJob.Drafts, "drafts")]
    [InlineData(DocumentMaintenanceJob.Audit, "audit")]
    [InlineData(DocumentMaintenanceJob.Idempotency, "idempotency")]
    public async Task An_older_executions_page_is_read_from_the_route_of_its_job_before_the_given_run(DocumentMaintenanceJob job, string expectedJobPath)
    {
        // Arrange
        var runId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var before = new DocumentMaintenanceExecutionCursorDto(new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero), runId);
        using var api = RecordedApi.Replying("""{"executions":[],"next":null}""", HttpStatusCode.OK);
        var client = new DocumentMaintenanceApiClient(api.Client);

        // Act
        var outcome = await client.ReadExecutions(job, before, TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe(
            $"GET /api/v1/operations/document-maintenance/{expectedJobPath}/executions?beforeStartedAt=2026-12-09T09%3A00%3A00.0000000%2B00%3A00&beforeRunId={runId:D}");
        var page = outcome.ShouldSucceed();
        page.Executions.ShouldBeEmpty();
        page.Next.ShouldBeNull();
    }

    [Fact]
    public async Task An_unknown_job_is_refused_before_any_request_is_sent()
    {
        // Arrange
        var requestCount = 0;
        using var http = ContractHttpClientTestHelper.CreateClient(_ =>
        {
            requestCount++;
            return ContractHttpClientTestHelper.JsonResponse("""{"runs":[]}""", HttpStatusCode.OK);
        });
        var client = new DocumentMaintenanceApiClient(http);
        Func<Task> read = async () => await client.Read((DocumentMaintenanceJob)99, before: null, TestContext.Current.CancellationToken);

        // Act
        var exception = await read.ShouldThrow<ArgumentOutOfRangeException>();

        // Assert
        exception.ParamName.ShouldBe("job");
        requestCount.ShouldBe(0);
    }
}
