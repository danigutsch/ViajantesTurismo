using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using SharedKernel.AspNetCore.Authentication;
using SharedKernel.AspNetCore.Authentication.Bff;
using ViajantesTurismo.Management.Security;
using ViajantesTurismo.Resources;
using System.Security.Cryptography.X509Certificates;

namespace ViajantesTurismo.Management.Web;

/// <summary>
/// Configures the Management Web confidential OIDC BFF boundary.
/// </summary>
internal static class ManagementAuthenticationServiceCollectionExtensions
{
    private const string AdvisoryLockDataSourceName = "management-advisory-lock";
    private const string TokenCacheDataSourceName = "management-token-cache";
    private const int TokenCacheTimeoutSeconds = 5;

    /// <summary>
    /// Registers cookie, OIDC, data protection and token exchange services for the Management Web BFF.
    /// </summary>
    internal static void AddManagementAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var settings = ManagementAuthenticationSettings.Read(configuration, environment);

        services.AddManagementSecurityPersistence(settings.ConnectionString);
        services.AddSingleton(_ => CreateAdvisoryLockDataSource(settings.ConnectionString));
        services.AddKeyedSingleton(TokenCacheDataSourceName, (_, _) => CreateTokenCacheDataSource(settings.ConnectionString));
        services.TryAddSingleton(TimeProvider.System);

        services.AddManagementDataProtection(settings);
        services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultSignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            })
            .AddCookie(ConfigureSessionCookie)
            .AddOpenIdConnect(options => ConfigureOpenIdConnect(options, settings));

        services.AddServerSideTicketStore(configure: options =>
        {
            options.KeyPrefix = ManagementAuthenticationDefaults.TicketStoreKeyPrefix;
            options.AbsoluteLifetime = ManagementAuthenticationDefaults.SessionLifetime;
        });
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(ManagementAuthorization.StaffPolicy);
        services.AddSingleton<IUserSessionLock, PostgreSqlUserSessionLock>();
        services.AddSingleton<IUserTokenCacheConcurrency>(provider => new PostgreSqlUserTokenCacheConcurrency(
            provider.GetRequiredKeyedService<NpgsqlDataSource>(TokenCacheDataSourceName)));
        services.AddUserTokenManagement(options =>
        {
            options.CacheKeyPrefix = ManagementAuthenticationDefaults.UserTokenStoreKeyPrefix;
            options.SessionLifetime = ManagementAuthenticationDefaults.SessionLifetime;
        });
        services.AddBlazorServerCurrentUser();
    }

    private static void AddManagementDataProtection(this IServiceCollection services, ManagementAuthenticationSettings settings)
    {
        var dataProtection = services.AddDataProtection()
            .PersistKeysToDbContext<ManagementSecurityDbContext>()
            .SetApplicationName("ViajantesTurismo.Management.Web");
        if (!string.IsNullOrWhiteSpace(settings.DataProtectionCertificatePath))
        {
            var certificate = X509CertificateLoader.LoadPkcs12FromFile(
                settings.DataProtectionCertificatePath,
                settings.DataProtectionCertificatePassword);
            dataProtection.ProtectKeysWithCertificate(certificate);
        }
    }

    private static void ConfigureSessionCookie(CookieAuthenticationOptions options)
    {
        options.Cookie.Name = ManagementAuthenticationDefaults.CookieName;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.Path = "/";
        options.ExpireTimeSpan = ManagementAuthenticationDefaults.SessionLifetime;
        options.SlidingExpiration = false;
        options.LoginPath = ManagementAuthenticationDefaults.LoginPath;
        options.ReturnUrlParameter = ManagementAuthenticationDefaults.ReturnUrlParameter;
        options.Events.OnRedirectToAccessDenied = static context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    }

    private static void ConfigureOpenIdConnect(OpenIdConnectOptions options, ManagementAuthenticationSettings settings)
    {
        options.Authority = settings.Authority;
        options.ClientId = settings.ClientId;
        options.ClientSecret = settings.ClientSecret;
        options.ResponseType = "code";
        options.UsePkce = true;
        options.SaveTokens = false;
        options.MapInboundClaims = false;
        options.TokenValidationParameters.RoleClaimType = ApiAuthenticationDefaults.RolesClaimType;
        options.TokenValidationParameters.ValidIssuer = settings.Issuer;
        options.RequireHttpsMetadata = !settings.AllowHttpAuthority;
        options.Scope.Clear();
        options.Scope.Add("openid");
        options.Scope.Add("profile");
        options.Scope.Add("offline_access");
        options.Scope.Add(ApiAudienceNames.Admin);
        options.Scope.Add(ApiAudienceNames.Catalog);
        options.Scope.Add(ApiAudienceNames.Branding);
    }

    private static NpgsqlDataSource CreateAdvisoryLockDataSource(string connectionString)
    {
        var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString)
        {
            Name = AdvisoryLockDataSourceName
        };

        return dataSourceBuilder.Build();
    }

    private static NpgsqlDataSource CreateTokenCacheDataSource(string connectionString)
    {
        // Refresh can hold an advisory connection while replacing a cache entry.
        var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString)
        {
            Name = TokenCacheDataSourceName
        };
        dataSourceBuilder.ConnectionStringBuilder.Timeout = TokenCacheTimeoutSeconds;
        dataSourceBuilder.ConnectionStringBuilder.CommandTimeout = TokenCacheTimeoutSeconds;
        dataSourceBuilder.ConnectionStringBuilder.CancellationTimeout = 1000;
        dataSourceBuilder.ConnectionStringBuilder.IncludeErrorDetail = false;
        dataSourceBuilder.ConnectionStringBuilder.LogParameters = false;
        return dataSourceBuilder.Build();
    }
}
