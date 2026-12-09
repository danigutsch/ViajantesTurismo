using Microsoft.AspNetCore.Authentication.Cookies;
using SharedKernel.Testing;
using Microsoft.Extensions.Hosting;
using SharedKernel.AspNetCore.Authentication;
using SharedKernel.AspNetCore.Authentication.Bff;
using ViajantesTurismo.Management.Web;

namespace ViajantesTurismo.Management.WebTests;

/// <summary>
/// Verifies Management Web authentication startup configuration.
/// </summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[TestScope(TestScope.Integration)]
public sealed class ManagementAuthenticationServiceCollectionExtensionsTests
{
    [Fact]
    public void Production_configuration_requires_data_protection_key_encryption_settings()
    {
        // Arrange
        var configuration = ManagementAuthenticationTestConfiguration.Create();
        var environment = new TestHostEnvironment("ViajantesTurismo.Management.WebTests");

        // Act
        Action action = () => ManagementAuthenticationTestHost.Create(configuration, environment);

        // Assert
        var exception = action.ShouldThrow<InvalidOperationException>();
        exception.Message.ShouldContain("Authentication:DataProtection:CertificatePath", StringComparison.Ordinal);
    }

    [Fact]
    public void Development_configuration_requires_OIDC_and_security_store_settings()
    {
        // Arrange
        var configuration = ManagementAuthenticationTestConfiguration.Create(includeRequiredSettings: false);
        var environment = new TestHostEnvironment("ViajantesTurismo.Management.WebTests") { EnvironmentName = Environments.Development };

        // Act
        Action action = () => ManagementAuthenticationTestHost.Create(configuration, environment);

        // Assert
        var exception = action.ShouldThrow<InvalidOperationException>();
        exception.Message.ShouldContain("Authentication:Authority", StringComparison.Ordinal);
    }

    [Fact]
    public void An_authority_that_is_not_an_absolute_URI_is_rejected_at_startup()
    {
        // Arrange
        var configuration = ManagementAuthenticationTestConfiguration.Create(authority: "identity/realms/viajantes");
        var environment = new TestHostEnvironment("ViajantesTurismo.Management.WebTests") { EnvironmentName = Environments.Development };

        // Act
        Action action = () => ManagementAuthenticationTestHost.Create(configuration, environment);

        // Assert
        var exception = action.ShouldThrow<InvalidOperationException>();
        exception.Message.ShouldContain("must be an HTTPS absolute URI", StringComparison.Ordinal);
    }

    [Fact]
    public void Development_configuration_requires_explicit_keycloak_token_exchange_settings()
    {
        // Arrange
        var configuration = ManagementAuthenticationTestConfiguration.Create(includeTokenExchangeSettings: false);
        var environment = new TestHostEnvironment("ViajantesTurismo.Management.WebTests") { EnvironmentName = Environments.Development };

        // Act
        Action action = () => ManagementAuthenticationTestHost.Create(configuration, environment);

        // Assert
        var exception = action.ShouldThrow<InvalidOperationException>();
        exception.Message.ShouldContain("Authentication:TokenExchange:Enabled", StringComparison.Ordinal);
    }

    [Fact]
    public void Development_configuration_rejects_unsupported_token_exchange_providers()
    {
        // Arrange
        var configuration = ManagementAuthenticationTestConfiguration.Create(tokenExchangeProvider: "Keycloak2");
        var environment = new TestHostEnvironment("ViajantesTurismo.Management.WebTests") { EnvironmentName = Environments.Development };

        // Act
        Action action = () => ManagementAuthenticationTestHost.Create(configuration, environment);

        // Assert
        action.ShouldThrow<InvalidOperationException>();
    }

    [Theory]
    [InlineData("keycloak")]
    [InlineData("KEYCLOAK")]
    public async Task Development_configuration_accepts_keycloak_token_exchange_provider_regardless_of_casing(
        string tokenExchangeProvider)
    {
        // Arrange
        var configuration = ManagementAuthenticationTestConfiguration.Create(tokenExchangeProvider: tokenExchangeProvider);
        var environment = new TestHostEnvironment("ViajantesTurismo.Management.WebTests") { EnvironmentName = Environments.Development };

        // Act
        await using var host = ManagementAuthenticationTestHost.Create(configuration, environment);

        // Assert
        host.OpenIdConnectOptions.ShouldNotBeNull();
    }

    [Fact]
    public void Development_configuration_rejects_disabled_token_exchange()
    {
        // Arrange
        var configuration = ManagementAuthenticationTestConfiguration.Create(tokenExchangeEnabled: "false");
        var environment = new TestHostEnvironment("ViajantesTurismo.Management.WebTests") { EnvironmentName = Environments.Development };

        // Act
        Action action = () => ManagementAuthenticationTestHost.Create(configuration, environment);

        // Assert
        action.ShouldThrow<InvalidOperationException>();
    }

    [Fact]
    public void Development_configuration_rejects_HTTP_authority_without_the_explicit_opt_in()
    {
        // Arrange
        var configuration = ManagementAuthenticationTestConfiguration.Create(
            authority: "http://identity.example.test/realms/viajantes");
        var environment = new TestHostEnvironment("ViajantesTurismo.Management.WebTests") { EnvironmentName = Environments.Development };

        // Act
        Action action = () => ManagementAuthenticationTestHost.Create(configuration, environment);

        // Assert
        action.ShouldThrow<InvalidOperationException>();
    }

    [Fact]
    public void Development_configuration_rejects_unsupported_authority_schemes()
    {
        // Arrange
        var configuration = ManagementAuthenticationTestConfiguration.Create(
            allowHttpDevelopmentAuthority: true,
            authority: "ftp://identity.example.test/realms/viajantes");
        var environment = new TestHostEnvironment("ViajantesTurismo.Management.WebTests") { EnvironmentName = Environments.Development };

        // Act
        Action action = () => ManagementAuthenticationTestHost.Create(configuration, environment);

        // Assert
        action.ShouldThrow<InvalidOperationException>();
    }

    [Fact]
    public async Task Development_configuration_allows_HTTP_metadata_only_when_explicitly_enabled()
    {
        // Arrange
        var configuration = ManagementAuthenticationTestConfiguration.Create(allowHttpDevelopmentAuthority: true);
        var environment = new TestHostEnvironment("ViajantesTurismo.Management.WebTests") { EnvironmentName = Environments.Development };
        await using var host = ManagementAuthenticationTestHost.Create(configuration, environment);

        // Act
        var options = host.OpenIdConnectOptions;

        // Assert
        options.RequireHttpsMetadata.ShouldBeFalse();
        options.TokenValidationParameters.RoleClaimType.ShouldBe(ApiAuthenticationDefaults.RolesClaimType);
        options.UsePkce.ShouldBeTrue();
        options.SaveTokens.ShouldBeFalse();
        options.EventsType.ShouldBeNull();
        options.Scope.ShouldContain("offline_access");
        options.Scope.ShouldContain("admin-api");
        options.Scope.ShouldContain("catalog-api");
        options.Scope.ShouldContain("branding-api");
    }

    [Fact]
    public async Task Development_configuration_requires_https_metadata_by_default()
    {
        // Arrange
        var configuration = ManagementAuthenticationTestConfiguration.Create();
        var environment = new TestHostEnvironment("ViajantesTurismo.Management.WebTests") { EnvironmentName = Environments.Development };
        await using var host = ManagementAuthenticationTestHost.Create(configuration, environment);

        // Act
        var options = host.OpenIdConnectOptions;

        // Assert
        options.RequireHttpsMetadata.ShouldBeTrue();
    }

    [Fact]
    public async Task Names_the_advisory_lock_data_source_for_pool_metrics()
    {
        // Arrange
        var configuration = ManagementAuthenticationTestConfiguration.Create();
        var environment = new TestHostEnvironment("ViajantesTurismo.Management.WebTests") { EnvironmentName = Environments.Development };
        await using var host = ManagementAuthenticationTestHost.Create(configuration, environment);

        // Act
        host.ResolveAdvisoryLockDataSource();
        var poolNames = NpgsqlPoolNameObserver.Observe();

        // Assert
        poolNames.ShouldContain("management-advisory-lock");
    }

    [Fact]
    public async Task Configures_secure_server_side_management_sessions()
    {
        // Arrange
        var configuration = ManagementAuthenticationTestConfiguration.Create();
        var environment = new TestHostEnvironment("ViajantesTurismo.Management.WebTests") { EnvironmentName = Environments.Development };
        await using var host = ManagementAuthenticationTestHost.Create(configuration, environment);

        // Act
        var cookieOptions = host.CookieOptions;
        var ticketStoreOptions = host.TicketStoreOptions;
        var authorization = host.AuthorizationOptions;

        // Assert
        cookieOptions.Cookie.Name.ShouldBe("__Host-viajantes-management");
        cookieOptions.Cookie.HttpOnly.ShouldBeTrue();
        cookieOptions.Cookie.SecurePolicy.ShouldBe(Microsoft.AspNetCore.Http.CookieSecurePolicy.Always);
        cookieOptions.Cookie.SameSite.ShouldBe(Microsoft.AspNetCore.Http.SameSiteMode.Lax);
        cookieOptions.ExpireTimeSpan.ShouldBe(TimeSpan.FromHours(8));
        cookieOptions.SlidingExpiration.ShouldBeFalse();
        cookieOptions.EventsType.ShouldBeNull();
        cookieOptions.SessionStore.ShouldBeOfType<ServerSideTicketStore>();
        ticketStoreOptions.KeyPrefix.ShouldBe("management-ticket:");
        ticketStoreOptions.AbsoluteLifetime.ShouldBe(TimeSpan.FromHours(8));
        ticketStoreOptions.SlidingExpiration.ShouldBeNull();
        authorization.FallbackPolicy.ShouldNotBeNull();
    }

    [Theory]
    [InlineData("Admin", true)]
    [InlineData("Operator", true)]
    [InlineData("Reader", true)]
    [InlineData("OperationsScheduleController", true)]
    [InlineData("Visitor", false)]
    [InlineData(null, false)]
    public async Task Fallback_policy_admits_only_authenticated_users_with_a_staff_role(string? role, bool admitted)
    {
        // Arrange
        var configuration = ManagementAuthenticationTestConfiguration.Create();
        var environment = new TestHostEnvironment("ViajantesTurismo.Management.WebTests") { EnvironmentName = Environments.Development };
        await using var host = ManagementAuthenticationTestHost.Create(configuration, environment);
        var identity = new System.Security.Claims.ClaimsIdentity("test", "name", "roles");
        if (role is not null)
        {
            identity.AddClaim(new System.Security.Claims.Claim("roles", role));
        }

        // Act
        var result = await host.Admits(new System.Security.Claims.ClaimsPrincipal(identity), host.AuthorizationOptions.FallbackPolicy.ShouldNotBeNull());

        // Assert
        result.ShouldBe(admitted);
    }

    [Fact]
    public async Task A_denied_request_ends_with_forbidden_instead_of_a_redirect()
    {
        // Arrange
        var configuration = ManagementAuthenticationTestConfiguration.Create();
        var environment = new TestHostEnvironment("ViajantesTurismo.Management.WebTests") { EnvironmentName = Environments.Development };
        await using var host = ManagementAuthenticationTestHost.Create(configuration, environment);
        var options = host.CookieOptions;
        var httpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        var scheme = new Microsoft.AspNetCore.Authentication.AuthenticationScheme(
            CookieAuthenticationDefaults.AuthenticationScheme, null, typeof(CookieAuthenticationHandler));
        var redirect = new Microsoft.AspNetCore.Authentication.RedirectContext<CookieAuthenticationOptions>(
            httpContext, scheme, options, new Microsoft.AspNetCore.Authentication.AuthenticationProperties(), "/Account/AccessDenied");

        // Act
        await options.Events.RedirectToAccessDenied(redirect);

        // Assert
        httpContext.Response.StatusCode.ShouldBe(403);
        httpContext.Response.Headers.Location.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_challenge_goes_through_the_sign_in_endpoint_with_a_local_return_URL()
    {
        // Arrange
        var configuration = ManagementAuthenticationTestConfiguration.Create();
        var environment = new TestHostEnvironment("ViajantesTurismo.Management.WebTests") { EnvironmentName = Environments.Development };
        await using var host = ManagementAuthenticationTestHost.Create(configuration, environment);

        // Act
        var authentication = host.AuthenticationOptions;
        var cookieOptions = host.CookieOptions;

        // Assert
        authentication.DefaultChallengeScheme.ShouldBe(CookieAuthenticationDefaults.AuthenticationScheme);
        authentication.DefaultAuthenticateScheme.ShouldBe(CookieAuthenticationDefaults.AuthenticationScheme);
        cookieOptions.LoginPath.Value.ShouldBe("/login");
        cookieOptions.ReturnUrlParameter.ShouldBe("returnUrl");
    }

    [Fact]
    public async Task Keeps_user_tokens_server_side_for_the_session_lifetime_and_locks_sessions_in_postgresql()
    {
        // Arrange
        var configuration = ManagementAuthenticationTestConfiguration.Create();
        var environment = new TestHostEnvironment("ViajantesTurismo.Management.WebTests") { EnvironmentName = Environments.Development };
        await using var host = ManagementAuthenticationTestHost.Create(configuration, environment);

        // Act
        var tokenOptions = host.UserTokenOptions;
        var sessionLock = host.SessionLock;
        var tokenManager = host.UserTokenManager;

        // Assert
        tokenOptions.CacheKeyPrefix.ShouldBe("management-user-token:");
        tokenOptions.SessionLifetime.ShouldBe(TimeSpan.FromHours(8));
        tokenOptions.RevokeRefreshTokenOnSignOut.ShouldBeTrue();
        tokenOptions.RejectCookieWithoutTokenSession.ShouldBeTrue();
        sessionLock.ShouldBeOfType<PostgreSqlUserSessionLock>();
        tokenManager.ShouldNotBeNull();
    }
}
