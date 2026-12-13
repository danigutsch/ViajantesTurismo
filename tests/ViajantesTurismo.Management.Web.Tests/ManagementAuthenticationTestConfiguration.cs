using Microsoft.Extensions.Configuration;
using SharedKernel.AspNetCore.Authentication;

namespace ViajantesTurismo.Management.Web.Tests;

/// <summary>Builds in-memory authentication configuration for management web tests.</summary>
internal static class ManagementAuthenticationTestConfiguration
{
    /// <summary>Builds configuration from the settings produced by <see cref="CreateSettings" />.</summary>
    public static IConfiguration Create(
        bool allowHttpDevelopmentAuthority = false,
        bool includeRequiredSettings = true,
        string authority = "https://identity.example.test/realms/viajantes",
        string? issuer = null)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(CreateSettings(
                allowHttpDevelopmentAuthority,
                includeRequiredSettings,
                authority,
                issuer))
            .Build();
    }

    /// <summary>Builds the authentication settings, optionally omitting the required entries.</summary>
    public static Dictionary<string, string?> CreateSettings(
        bool allowHttpDevelopmentAuthority = false,
        bool includeRequiredSettings = true,
        string authority = "https://identity.example.test/realms/viajantes",
        string? issuer = null)
    {
        var settings = new Dictionary<string, string?>
        {
            [ApiAuthenticationDefaults.AllowHttpDevelopmentAuthorityConfigurationKey] = allowHttpDevelopmentAuthority.ToString()
        };

        if (includeRequiredSettings)
        {
            settings.Add(ApiAuthenticationDefaults.AuthorityConfigurationKey, authority);
            settings.Add(ApiAuthenticationDefaults.IssuerConfigurationKey, issuer ?? authority);
            settings.Add("Authentication:ClientId", "web-app");
            settings.Add("Authentication:ClientSecret", "client-secret");
            settings.Add("ConnectionStrings:security-database", "Host=localhost;Database=security;Username=security;Password=secret");
        }

        return settings;
    }
}
