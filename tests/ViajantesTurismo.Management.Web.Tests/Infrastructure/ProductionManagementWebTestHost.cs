using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.ServiceDiscovery;
using SharedKernel.Privacy;
using ViajantesTurismo.Management.Web.Components;

namespace ViajantesTurismo.Management.Web.Tests.Infrastructure;

/// <summary>Hosts Management Web as <c>Production</c> with the settings that environment requires, including a throwaway key-protection certificate.</summary>
internal sealed class ProductionManagementWebTestHost : IAsyncDisposable
{
    private const string CertificatePassword = "test-only";
    private readonly string _directory = Directory.CreateTempSubdirectory("vt-management-web-").FullName;
    private readonly WebApplicationFactory<App> _factory;

    /// <summary>
    /// Creates the host with the given <c>AllowedHosts</c> value. It states that clients connect directly, as test clients do, unless
    /// <paramref name="settings"/> says otherwise; those settings are applied last. When <paramref name="outbound"/> is set, it answers
    /// every request the host sends.
    /// </summary>
    public ProductionManagementWebTestHost(
        string allowedHosts,
        IReadOnlyDictionary<string, string?>? settings = null,
        HttpMessageHandler? outbound = null)
    {
        var certificatePath = Path.Combine(_directory, "data-protection.pfx");
        using (var key = RSA.Create(2048))
        {
            var request = new CertificateRequest("CN=management-web-tests", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var certificate = request.CreateSelfSigned(TimeProvider.System.GetUtcNow().AddDays(-1), TimeProvider.System.GetUtcNow().AddDays(1));
            File.WriteAllBytes(certificatePath, certificate.Export(X509ContentType.Pfx, CertificatePassword));
        }

        var configuration = ManagementAuthenticationTestConfiguration.CreateSettings();
        configuration["Authentication:DataProtection:CertificatePath"] = certificatePath;
        configuration["Authentication:DataProtection:CertificatePassword"] = CertificatePassword;
        configuration["AllowedHosts"] = allowedHosts;
        configuration["Security:ForwardedHeaders:DirectClientConnections"] = bool.TrueString;
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
        {
            configuration[key] = value;
        }

        _factory = WebApplicationTestHost.Create<App>(
            environment: Environments.Production,
            configureTestServices: services =>
            {
                if (outbound is not null)
                {
                    services.ConfigureHttpClientDefaults(http => http.ConfigurePrimaryHttpMessageHandler(() => outbound));
                }
            },
            configuration: configuration);
    }

    /// <summary>Starts the host on first use and returns a client for it.</summary>
    public HttpClient CreateClient() => _factory.CreateClient();

    /// <summary>Starts the host on first use and returns its services.</summary>
    public IServiceProvider Services => _factory.Services;

    /// <summary>Starts the host on first use and returns the cookies and data flows it declares.</summary>
    public PrivacyCatalog PrivacyCatalog => _factory.Services.GetRequiredService<PrivacyCatalog>();

    /// <summary>Starts the host, which must refuse to start, and returns the reason it gives.</summary>
    public Exception StartupFailure() => _factory.StartupFailure();

    /// <summary>Starts the host on first use and returns a client with the defaults that the host gives every outbound client.</summary>
    public HttpClient CreateOutboundClient(Uri baseAddress)
    {
        var client = _factory.Services.GetRequiredService<IHttpClientFactory>().CreateClient("outbound");
        client.BaseAddress = baseAddress;
        return client;
    }

    /// <summary>Starts the host on first use and reads the schemes a service name may resolve to: whether every scheme is allowed, and the listed ones.</summary>
    public (bool AllowAllSchemes, string[] AllowedSchemes) ReadServiceSchemes()
    {
        var discovery = _factory.Services.GetRequiredService<IOptions<ServiceDiscoveryOptions>>().Value;
        return (discovery.AllowAllSchemes, [.. discovery.AllowedSchemes]);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        Directory.Delete(_directory, recursive: true);
    }
}
