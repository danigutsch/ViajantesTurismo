using Microsoft.AspNetCore.Mvc;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Admin.Api.Tests.Api;

/// <summary>Covers how the create endpoints answer a missing identifier, a repeated create and any other conflict.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[Trait(TestTraitNames.HostName, TestTraitValues.TestServerHost)]
public sealed class RepeatedCreateEndpointTests
{
    [Theory]
    [MemberData(nameof(CreateRequestCase.Routes), MemberType = typeof(CreateRequestCase))]
    public async Task A_repeated_create_and_another_conflict_carry_different_codes(string route)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var repeatedHost = OutcomeTestHost.Create(new FailingSender(CreationErrors.AlreadyCreated()));
        await using var duplicateHost = OutcomeTestHost.Create(new FailingSender(Result.Conflict(detail: "The name is taken.")));
        using var repeatedClient = repeatedHost.CreateClient();
        using var duplicateClient = duplicateHost.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(repeatedClient, "Admin");
        AdminApiTestHost.ConfigureAuthenticatedClient(duplicateClient, "Admin");
        using var repeatedRequest = CreateRequestCase.Create(route, Guid.CreateVersion7());
        using var duplicateRequest = CreateRequestCase.Create(route, Guid.CreateVersion7());

        // Act
        using var repeated = await repeatedClient.SendAsync(repeatedRequest, ct);
        using var duplicate = await duplicateClient.SendAsync(duplicateRequest, ct);
        var repeatedProblem = await repeated.Content.ReadFromJsonAsync<ProblemDetails>(ct);
        var duplicateProblem = await duplicate.Content.ReadFromJsonAsync<ProblemDetails>(ct);

        // Assert
        repeated.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        repeatedProblem.ShouldNotBeNull().ProblemCode().ShouldBe(ApiProblemCodes.AlreadyCreated);
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        duplicateProblem.ShouldNotBeNull().ProblemCode().ShouldBe("conflict");
        duplicateProblem.Detail.ShouldBe("The name is taken.");
    }

    [Theory]
    [MemberData(nameof(CreateRequestCase.Routes), MemberType = typeof(CreateRequestCase))]
    public async Task A_create_without_an_identifier_is_a_bad_request_that_reaches_no_handler(string route)
    {
        // Arrange
        var sender = new FixedOutcomeSender(ResultStatus.Ok);
        await using var host = OutcomeTestHost.Create(sender);
        using var client = host.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var request = CreateRequestCase.CreateWithoutId(route);

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        sender.Requests.ShouldBeEmpty();
    }
}
