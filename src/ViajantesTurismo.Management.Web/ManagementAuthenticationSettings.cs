using SharedKernel.AspNetCore.Authentication;

namespace ViajantesTurismo.Management.Web;

/// <summary>
/// Validated settings of the Management Web OIDC boundary. A class instead of a record, so it never prints its secrets.
/// </summary>
internal sealed class ManagementAuthenticationSettings
{
    /// <summary>Gets the OIDC authority.</summary>
    public required string Authority
    {
        get; init;
    }

    /// <summary>Gets the issuer that tokens must carry.</summary>
    public required string Issuer
    {
        get; init;
    }

    /// <summary>Gets the confidential client identifier.</summary>
    public required string ClientId
    {
        get; init;
    }

    /// <summary>Gets the confidential client secret.</summary>
    public required string ClientSecret
    {
        get; init;
    }

    /// <summary>Gets the connection string of the security database.</summary>
    public required string ConnectionString
    {
        get; init;
    }

    /// <summary>Gets the path of the certificate that protects the data protection keys; optional in Development only.</summary>
    public string? DataProtectionCertificatePath
    {
        get; init;
    }

    /// <summary>Gets the password of the data protection certificate.</summary>
    public string? DataProtectionCertificatePassword
    {
        get; init;
    }

    /// <summary>Gets whether the authority may use HTTP, which only Development can allow.</summary>
    public bool AllowHttpAuthority
    {
        get; init;
    }

    /// <summary>Reads the settings and refuses an incomplete or insecure configuration.</summary>
    /// <param name="configuration">The host configuration.</param>
    /// <param name="environment">The host environment.</param>
    /// <returns>The validated settings.</returns>
    /// <exception cref="InvalidOperationException">Thrown when a required setting is missing or an authority is not secure.</exception>
    public static ManagementAuthenticationSettings Read(IConfiguration configuration, IHostEnvironment environment)
    {
        var allowHttpAuthority = environment.IsDevelopment()
            && configuration.GetValue<bool>(ApiAuthenticationDefaults.AllowHttpDevelopmentAuthorityConfigurationKey);
        var settings = new ManagementAuthenticationSettings
        {
            Authority = Required(configuration[ApiAuthenticationDefaults.AuthorityConfigurationKey]),
            Issuer = Required(configuration[ApiAuthenticationDefaults.IssuerConfigurationKey]),
            ClientId = Required(configuration[ManagementAuthenticationDefaults.ClientIdConfigurationKey]),
            ClientSecret = Required(configuration[ManagementAuthenticationDefaults.ClientSecretConfigurationKey]),
            ConnectionString = Required(
                configuration.GetConnectionString(ManagementAuthenticationDefaults.SecurityDatabaseConnectionName)),
            DataProtectionCertificatePath = configuration[ManagementAuthenticationDefaults.DataProtectionCertificatePathConfigurationKey],
            DataProtectionCertificatePassword = configuration[ManagementAuthenticationDefaults.DataProtectionCertificatePasswordConfigurationKey],
            AllowHttpAuthority = allowHttpAuthority
        };

        ValidateAuthorityUri(settings.Authority, ApiAuthenticationDefaults.AuthorityConfigurationKey, allowHttpAuthority);
        ValidateAuthorityUri(settings.Issuer, ApiAuthenticationDefaults.IssuerConfigurationKey, allowHttpAuthority);
        if (!environment.IsDevelopment()
            && (string.IsNullOrWhiteSpace(settings.DataProtectionCertificatePath)
                || string.IsNullOrWhiteSpace(settings.DataProtectionCertificatePassword)))
        {
            throw new InvalidOperationException(
                "Authentication:DataProtection:CertificatePath and "
                + "Authentication:DataProtection:CertificatePassword must be set outside Development.");
        }

        return settings;
    }

    private static string Required(string? value) => string.IsNullOrWhiteSpace(value)
        ? throw new InvalidOperationException(
            "Authentication:Authority, Authentication:Issuer, Authentication:ClientId, "
            + "Authentication:ClientSecret, and ConnectionStrings:security-database must be set.")
        : value;

    private static void ValidateAuthorityUri(string value, string configurationKey, bool allowHttpAuthority)
    {
        var isAllowed = Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && (string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
                || (allowHttpAuthority && string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)));
        if (!isAllowed)
        {
            throw new InvalidOperationException(
                $"{configurationKey} must be an HTTPS absolute URI outside an explicitly configured Development environment.");
        }
    }
}
