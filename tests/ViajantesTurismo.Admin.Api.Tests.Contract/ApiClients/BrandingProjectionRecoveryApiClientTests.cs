using System.Net;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using SharedKernel.Testing.Contracts;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

[Trait(TestTraitNames.CategoryName, TestTraitValues.ContractCategory)]
public sealed class BrandingProjectionRecoveryApiClientTests
{
    [Theory]
    [InlineData("{}")]
    [InlineData("""{"isRecovering":false,"sourceEpoch":"0199f0aa-0000-7000-8000-000000000001"}""")]
    [InlineData("""{"isRecovering":false,"sourceRevision":4}""")]
    [InlineData("""{"isRecovering":false,"recoveringSince":"2026-11-28T09:00:00Z"}""")]
    [InlineData("""
        {"isRecovering":false,"authorizedReseed":{"eventId":"0199f0aa-0000-7000-8000-00000000000e",
          "sourceEpoch":"0199f0aa-0000-7000-8000-000000000001","sourceRevision":1,"authorizedAt":"2026-11-28T09:00:00Z"}}
        """)]
    public async Task Read_rejects_a_missing_state_or_an_inconsistent_watermark(string payload)
    {
        // Arrange
        using var http = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse(payload, HttpStatusCode.OK));
        var client = new BrandingProjectionRecoveryApiClient(http);

        // Act
        var outcome = await client.Read(TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
        outcome.Value.ShouldBeNull();
    }

    [Fact]
    public async Task Read_accepts_a_lost_projection_waiting_for_its_authorized_reseed()
    {
        // Arrange
        const string payload = """
            {"isRecovering":true,"recoveringSince":"2026-11-28T09:00:00Z","authorizedReseed":{
              "eventId":"0199f0aa-0000-7000-8000-00000000000e","sourceEpoch":"0199f0aa-0000-7000-8000-000000000001",
              "sourceRevision":1,"authorizedAt":"2026-11-28T09:30:00Z"}}
            """;
        string? path = null;
        using var http = ContractHttpClientTestHelper.CreateClient(request =>
        {
            path = request.RequestUri?.AbsolutePath;
            return ContractHttpClientTestHelper.JsonResponse(payload, HttpStatusCode.OK);
        });
        var client = new BrandingProjectionRecoveryApiClient(http);

        // Act
        var outcome = await client.Read(TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        path.ShouldBe("/api/v1/operations/branding-recovery");
        var status = outcome.Value.ShouldNotBeNull();
        status.IsRecovering.ShouldBeTrue();
        status.SourceEpoch.ShouldBeNull();
        status.AuthorizedReseed.ShouldNotBeNull().SourceRevision.ShouldBe(1);
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent, HttpOutcomeKind.Succeeded)]
    [InlineData(HttpStatusCode.Conflict, HttpOutcomeKind.Conflict)]
    [InlineData(HttpStatusCode.Forbidden, HttpOutcomeKind.Forbidden)]
    public async Task Actions_post_to_their_routes_and_map_the_documented_outcomes(HttpStatusCode status, HttpOutcomeKind expected)
    {
        // Arrange
        List<string?> paths = [];
        using var http = ContractHttpClientTestHelper.CreateClient(request =>
        {
            paths.Add($"{request.Method} {request.RequestUri?.AbsolutePath}");
            return status == HttpStatusCode.NoContent
                ? new HttpResponseMessage(status)
                : ContractHttpClientTestHelper.JsonResponse("""{"detail":"refused"}""", status);
        });
        var client = new BrandingProjectionRecoveryApiClient(http);
        var ct = TestContext.Current.CancellationToken;

        // Act
        var begin = await client.Begin(new CreateBrandingProjectionRecoveryDto { RequestId = Guid.CreateVersion7(), Confirmed = true, Reason = "Lost" }, ct);
        var reseed = await client.AuthorizeReseed(new CreateBrandingReseedAuthorizationDto
        {
            RequestId = Guid.CreateVersion7(),
            Confirmed = true,
            Reason = "Republish",
            IncidentReference = "INC-42",
            EventId = Guid.CreateVersion7(),
            TargetSourceEpoch = Guid.CreateVersion7(),
            TargetSourceRevision = 1,
        }, ct);

        // Assert
        begin.Kind.ShouldBe(expected);
        reseed.Kind.ShouldBe(expected);
        paths.ShouldBe(["POST /api/v1/operations/branding-recovery/begin", "POST /api/v1/operations/branding-recovery/reseed-authorization"]);
    }

    [Fact]
    public async Task Actions_map_a_validation_problem_without_exposing_the_request()
    {
        // Arrange
        using var http = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse(
            """{"title":"One or more validation errors occurred.","status":400,"errors":{"brandingRecovery":["The Branding recovery request is not valid."]}}""",
            HttpStatusCode.BadRequest));
        var client = new BrandingProjectionRecoveryApiClient(http);
        var request = new CreateBrandingProjectionRecoveryDto { RequestId = Guid.CreateVersion7(), Confirmed = false, Reason = "Private reason" };

        // Act
        var outcome = await client.Begin(request, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.ValidationProblem);
        request.ToString().ShouldNotContain("Private reason", StringComparison.Ordinal);
    }
}
