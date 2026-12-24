using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.AspNetCore.Authentication;
using SharedKernel.AspNetCore.Authentication.Bff;
using SharedKernel.AspNetCore.Authentication.Bff.Npgsql;
using SharedKernel.Privacy;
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
    private const string LockKeyPurpose = "ViajantesTurismo.Management.Web.UserSession:";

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
        services.AddPostgreSqlBffCoordination(settings.ConnectionString, options =>
        {
            options.LockKeyPurpose = LockKeyPurpose;
            options.Schema = ManagementSecurityDefaults.SchemaName;
            options.Table = ManagementSecurityDefaults.TicketTableName;
            options.AdvisoryLockDataSourceName = AdvisoryLockDataSourceName;
            options.TokenCacheDataSourceName = TokenCacheDataSourceName;
        });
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
        services.AddProcessingDeclaration(SessionCookieDeclaration());

        services.AddServerSideTicketStore(configure: options =>
        {
            options.KeyPrefix = ManagementAuthenticationDefaults.TicketStoreKeyPrefix;
            options.AbsoluteLifetime = ManagementAuthenticationDefaults.SessionLifetime;
        });
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(ManagementAuthorization.StaffPolicy);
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

    /// <summary>
    /// Declares the session cookie under the name this site gives it, which the backend-for-frontend packages cannot know.
    /// </summary>
    private static ProcessingDeclaration SessionCookieDeclaration() =>
        new(
            "Management session",
            "Keeps a member of staff signed in to the management site.",
            ConsentCategory.StrictlyNecessary,
            [
                new CookieDeclaration(
                    ManagementAuthenticationDefaults.CookieName,
                    "Holds the identifier of the sign-in session that the server keeps, in chunks when it is large.",
                    ConsentCategory.StrictlyNecessary,
                    ManagementAuthenticationDefaults.SessionLifetime,
                    isPrefix: true),
            ]);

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
        options.Events.OnRedirectToAccessDenied = static context => ManagementAccessDeniedResponse.Write(context.HttpContext);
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
}
