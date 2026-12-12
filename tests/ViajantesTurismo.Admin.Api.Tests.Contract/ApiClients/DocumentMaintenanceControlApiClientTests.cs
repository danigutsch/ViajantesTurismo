using System.Net;
using HttpOutcomeKind = SharedKernel.HttpClients.HttpOutcomeKind;
using ContractHttp = SharedKernel.Testing.Contracts.ContractHttpClientTestHelper;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.ContractCategory)]
public sealed class DocumentMaintenanceControlApiClientTests
{
    private static readonly CreateDocumentMaintenanceControlDto Request = new()
    {
        RequestId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
        Confirmed = true,
        Reason = "Storage maintenance window",
    };

    [Theory]
    [InlineData(DocumentMaintenanceJob.Drafts, DocumentMaintenanceControlKind.Pause, "drafts/pause")]
    [InlineData(DocumentMaintenanceJob.Audit, DocumentMaintenanceControlKind.Resume, "audit/resume")]
    [InlineData(DocumentMaintenanceJob.Idempotency, DocumentMaintenanceControlKind.Trigger, "idempotency/trigger")]
    [InlineData(DocumentMaintenanceJob.Drafts, DocumentMaintenanceControlKind.Retry, "drafts/retry")]
    public async Task Each_control_posts_the_confirmed_request_to_the_route_of_its_job(
        DocumentMaintenanceJob job, DocumentMaintenanceControlKind control, string expectedRoute)
    {
        // Arrange
        var request = string.Empty;
        string? body = null;
        using var httpClient = ContractHttp.CreateClient(async (message, ct) =>
        {
            request = $"{message.Method} {message.RequestUri?.PathAndQuery}";
            body = message.Content is null ? null : await message.Content.ReadAsStringAsync(ct);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        var sut = new DocumentMaintenanceControlApiClient(httpClient);

        // Act
        var outcome = await sut.Apply(job, control, Request, TestContext.Current.CancellationToken);

        // Assert
        request.ShouldBe($"POST /api/v1/operations/document-maintenance/{expectedRoute}");
        var sent = body.ShouldNotBeNull();
        sent.ShouldContain("\"requestId\":\"11111111-1111-1111-1111-111111111111\"", StringComparison.Ordinal);
        sent.ShouldContain("\"confirmed\":true", StringComparison.Ordinal);
        sent.ShouldContain("\"reason\":\"Storage maintenance window\"", StringComparison.Ordinal);
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, HttpOutcomeKind.Conflict)]
    [InlineData(HttpStatusCode.Forbidden, HttpOutcomeKind.Forbidden)]
    [InlineData(HttpStatusCode.NotFound, HttpOutcomeKind.NotFound)]
    [InlineData(HttpStatusCode.OK, HttpOutcomeKind.UnexpectedStatus)]
    public async Task A_control_reports_a_refusal_with_its_status(HttpStatusCode status, HttpOutcomeKind expected)
    {
        // Arrange
        using var httpClient = ContractHttp.CreateClient(_ => new HttpResponseMessage(status));
        var sut = new DocumentMaintenanceControlApiClient(httpClient);

        // Act
        var outcome = await sut.Apply(
            DocumentMaintenanceJob.Audit, DocumentMaintenanceControlKind.Pause, Request, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(expected);
        outcome.StatusCode.ShouldBe(status);
    }

    [Fact]
    public async Task A_control_names_the_refused_field_of_a_validation_problem()
    {
        // Arrange
        using var httpClient = ContractHttp.CreateClient(_ => ContractHttp.JsonResponse(
            """{"errors":{"Reason":["A reason is required."]}}""",
            HttpStatusCode.BadRequest));
        var sut = new DocumentMaintenanceControlApiClient(httpClient);

        // Act
        var outcome = await sut.Apply(
            DocumentMaintenanceJob.Drafts, DocumentMaintenanceControlKind.Pause, Request, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.ValidationProblem);
        outcome.ValidationErrors.ShouldNotBeNull()["Reason"].ShouldHaveSingleItem().ShouldBe("A reason is required.");
    }

    [Theory]
    [InlineData((DocumentMaintenanceJob)99, DocumentMaintenanceControlKind.Pause, "job")]
    [InlineData(DocumentMaintenanceJob.Drafts, (DocumentMaintenanceControlKind)99, "control")]
    public async Task An_unknown_job_or_control_is_refused_before_any_request_is_sent(
        DocumentMaintenanceJob job, DocumentMaintenanceControlKind control, string expectedParameter)
    {
        // Arrange
        var requestCount = 0;
        using var httpClient = ContractHttp.CreateClient(_ =>
        {
            requestCount++;
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        var sut = new DocumentMaintenanceControlApiClient(httpClient);
        Func<Task> apply = async () => await sut.Apply(job, control, Request, TestContext.Current.CancellationToken);

        // Act
        var exception = await apply.ShouldThrow<ArgumentOutOfRangeException>();

        // Assert
        exception.ParamName.ShouldBe(expectedParameter);
        requestCount.ShouldBe(0);
    }

    [Fact]
    public async Task A_control_requires_a_request()
    {
        // Arrange
        using var httpClient = ContractHttp.CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        var sut = new DocumentMaintenanceControlApiClient(httpClient);
        Func<Task> apply = async () => await sut.Apply(
            DocumentMaintenanceJob.Drafts, DocumentMaintenanceControlKind.Pause, null!, TestContext.Current.CancellationToken);

        // Act
        var exception = await apply.ShouldThrow<ArgumentNullException>();

        // Assert
        exception.ParamName.ShouldBe("request");
    }
}
