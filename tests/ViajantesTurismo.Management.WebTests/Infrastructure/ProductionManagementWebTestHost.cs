using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;
using ViajantesTurismo.Management.Web.Components.Pages.Customers.Create;

namespace ViajantesTurismo.Management.WebTests.Infrastructure;

/// <summary>Hosts Management Web as <c>Production</c> with the settings that environment requires, including a throwaway key-protection certificate.</summary>
internal sealed class ProductionManagementWebTestHost : IAsyncDisposable
{
    private const string CertificatePassword = "test-only";
    private readonly string _directory = Directory.CreateTempSubdirectory("vt-management-web-").FullName;
    private readonly WebApplicationFactory<CustomerCreationState> _factory;

    /// <summary>Creates the host with the given <c>AllowedHosts</c> value.</summary>
    public ProductionManagementWebTestHost(string allowedHosts)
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
        _factory = WebApplicationTestHost.Create<CustomerCreationState>(
            environment: Environments.Production,
            configuration: configuration);
    }

    /// <summary>Starts the host on first use and returns a client for it.</summary>
    public HttpClient CreateClient() => _factory.CreateClient();

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        Directory.Delete(_directory, recursive: true);
    }
}
