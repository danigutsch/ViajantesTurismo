using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using SharedKernel.AspNetCore.Authentication;
using SharedKernel.Testing;

namespace ViajantesTurismo.Admin.ApiServiceTests.Branding;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[TestHost(TestHost.TestServer)]
public sealed class BrandingRecoveryAuthorizationTests
{
    private const string RecoveryRoute = "/api/v1/operations/branding-recovery";
    private const string Begin = "/begin";
    private const string Reseed = "/reseed-authorization";
    private const string Status = "";

    [Theory]
    [InlineData("Reader", "GET", Status)]
    [InlineData("Reader", "POST", Begin)]
    [InlineData("Reader", "POST", Reseed)]
    [InlineData("Operator", "GET", Status)]
    [InlineData("Operator", "POST", Begin)]
    [InlineData("Operator", "POST", Reseed)]
    [InlineData("OperationsScheduleController", "GET", Status)]
    [InlineData("OperationsScheduleController", "POST", Begin)]
    [InlineData("OperationsScheduleController", "POST", Reseed)]
    [InlineData("Guest", "POST", Begin)]
    [InlineData("Guest", "POST", Reseed)]
    public async Task A_role_other_than_admin_cannot_read_or_run_branding_recovery(string role, string method, string segment)
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create();
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, role);
        using var request = AdminApiMutationRequestFactory.Create(method, $"{RecoveryRoute}{segment}");

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("GET", Status)]
    [InlineData("POST", Begin)]
    [InlineData("POST", Reseed)]
    public async Task An_anonymous_caller_cannot_read_or_run_branding_recovery(string method, string segment)
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create();
        using var client = factory.CreateClient();
        using var request = AdminApiMutationRequestFactory.Create(method, $"{RecoveryRoute}{segment}");

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_raw_permission_claim_cannot_run_branding_recovery()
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
                    identity.AddClaim(new Claim(ApiAuthenticationDefaults.PermissionClaimType, "operations.branding.recovery"));
                };
            }));
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Reader");
        using var request = AdminApiMutationRequestFactory.Create("POST", RecoveryRoute + Begin);

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData(Begin)]
    [InlineData(Reseed)]
    public async Task The_admin_role_reaches_input_validation_without_any_other_role(string segment)
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create();
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var request = AdminApiMutationRequestFactory.Create("POST", $"{RecoveryRoute}{segment}");

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
    }
}
