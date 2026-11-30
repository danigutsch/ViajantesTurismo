using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using SharedKernel.AspNetCore.Authentication;
using SharedKernel.Testing;

namespace ViajantesTurismo.Admin.ApiServiceTests.Operations;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[TestHost(TestHost.TestServer)]
public sealed class DispositionHistoryAuthorizationTests
{
    private const string Watermarks = "/watermarks";
    private const string Export = "/export";
    private const string Replay = "/replay";

    [Theory]
    [InlineData("Reader", Watermarks)]
    [InlineData("Reader", Export)]
    [InlineData("Reader", Replay)]
    [InlineData("Operator", Watermarks)]
    [InlineData("Operator", Export)]
    [InlineData("Operator", Replay)]
    [InlineData("OperationsScheduleController", Watermarks)]
    [InlineData("OperationsScheduleController", Export)]
    [InlineData("OperationsScheduleController", Replay)]
    [InlineData("Guest", Watermarks)]
    [InlineData("Guest", Export)]
    [InlineData("Guest", Replay)]
    public async Task A_role_other_than_admin_cannot_record_export_or_replay_the_disposition_history(string role, string segment)
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create();
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, role);
        using var request = AdminApiMutationRequestFactory.Create("POST", $"{DispositionHistoryApiScenario.Route}{segment}");

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData(Watermarks)]
    [InlineData(Export)]
    [InlineData(Replay)]
    public async Task An_anonymous_caller_cannot_record_export_or_replay_the_disposition_history(string segment)
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create();
        using var client = factory.CreateClient();
        using var request = AdminApiMutationRequestFactory.Create("POST", $"{DispositionHistoryApiScenario.Route}{segment}");

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(Watermarks)]
    [InlineData(Export)]
    [InlineData(Replay)]
    public async Task A_raw_permission_claim_cannot_reach_the_disposition_history(string segment)
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create(services =>
            services.PostConfigureAll<JwtBearerOptions>(options =>
            {
                var onTokenValidated = options.Events.OnTokenValidated;
                options.Events.OnTokenValidated = async context =>
                {
                    await onTokenValidated(context);
                    var identity = context.Principal?.Identity as ClaimsIdentity
                        ?? throw new InvalidOperationException("The test token requires a claims identity.");
                    identity.AddClaim(new Claim(ApiAuthenticationDefaults.PermissionClaimType, "operations.disposition-history"));
                };
            }));
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Reader");
        using var request = AdminApiMutationRequestFactory.Create("POST", $"{DispositionHistoryApiScenario.Route}{segment}");

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData(Watermarks, HttpStatusCode.BadRequest)]
    [InlineData(Export, HttpStatusCode.Conflict)]
    [InlineData(Replay, HttpStatusCode.BadRequest)]
    public async Task The_admin_role_alone_reaches_each_operation(string segment, HttpStatusCode expected)
    {
        // Arrange
        await using var scenario = DispositionHistoryApiScenario.Create();
        using var request = AdminApiMutationRequestFactory.Create("POST", $"{DispositionHistoryApiScenario.Route}{segment}");

        // Act
        using var response = await scenario.Send(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expected);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
    }
}
