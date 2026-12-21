using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using SharedKernel.AspNetCore.Authentication.Bff;

namespace ViajantesTurismo.Management.Web.Tests;

/// <summary>Service provider hosting management authentication registrations for tests.</summary>
internal sealed class ManagementAuthenticationTestHost : IAsyncDisposable
{
    private readonly ServiceProvider _provider;

    private ManagementAuthenticationTestHost(ServiceProvider provider)
    {
        _provider = provider;
    }

    /// <summary>OpenID Connect options resolved for the default scheme.</summary>
    public OpenIdConnectOptions OpenIdConnectOptions => _provider
        .GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
        .Get(OpenIdConnectDefaults.AuthenticationScheme);

    /// <summary>The configured default authentication schemes.</summary>
    public Microsoft.AspNetCore.Authentication.AuthenticationOptions AuthenticationOptions =>
        _provider.GetRequiredService<IOptions<Microsoft.AspNetCore.Authentication.AuthenticationOptions>>().Value;

    /// <summary>Cookie options resolved for the default scheme.</summary>
    public CookieAuthenticationOptions CookieOptions => _provider
        .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
        .Get(CookieAuthenticationDefaults.AuthenticationScheme);

    /// <summary>Server-side ticket store options.</summary>
    public ServerSideTicketStoreOptions TicketStoreOptions => _provider.GetRequiredService<IOptions<ServerSideTicketStoreOptions>>().Value;

    /// <summary>User token management options.</summary>
    public UserTokenManagementOptions UserTokenOptions => _provider.GetRequiredService<IOptions<UserTokenManagementOptions>>().Value;

    /// <summary>Registered session lock.</summary>
    public IUserSessionLock SessionLock => _provider.GetRequiredService<IUserSessionLock>();

    /// <summary>Registered user token manager.</summary>
    public UserTokenManager UserTokenManager => _provider.GetRequiredService<UserTokenManager>();

    /// <summary>Configured authorization options.</summary>
    public AuthorizationOptions AuthorizationOptions => _provider.GetRequiredService<IOptions<AuthorizationOptions>>().Value;

    /// <summary>Evaluates a policy for a principal with the registered authorization service.</summary>
    public async Task<bool> Admits(System.Security.Claims.ClaimsPrincipal user, AuthorizationPolicy policy) =>
        (await _provider.GetRequiredService<IAuthorizationService>().AuthorizeAsync(user, null, policy)).Succeeded;

    /// <summary>Resolves the registered advisory lock data source so its pool metrics are reported.</summary>
    public void ResolveAdvisoryLockDataSource()
    {
        _ = _provider.GetRequiredKeyedService<Npgsql.NpgsqlDataSource>("management-advisory-lock");
    }

    /// <summary>Builds a host from the configuration and environment.</summary>
    public static ManagementAuthenticationTestHost Create(IConfiguration configuration, TestHostEnvironment environment)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddManagementAuthentication(configuration, environment);
        return new ManagementAuthenticationTestHost(services.BuildServiceProvider());
    }

    /// <summary>Builds a host for the Development environment, where only the settings under test can stop startup.</summary>
    public static ManagementAuthenticationTestHost ForDevelopment(IConfiguration configuration) =>
        Create(
            configuration,
            new TestHostEnvironment("ViajantesTurismo.Management.Web.Tests") { EnvironmentName = Microsoft.Extensions.Hosting.Environments.Development });

    /// <summary>Disposes the underlying service provider.</summary>
    public async ValueTask DisposeAsync()
    {
        await _provider.DisposeAsync();
    }
}
