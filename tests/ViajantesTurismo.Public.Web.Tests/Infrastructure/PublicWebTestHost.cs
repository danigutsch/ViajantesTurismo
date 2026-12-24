using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.ServiceDiscovery;
using ViajantesTurismo.Public.Web.Components;

namespace ViajantesTurismo.Public.Web.Tests.Infrastructure;

/// <summary>Hosts the Public Web application with controlled dependencies for tests.</summary>
internal static class PublicWebTestHost
{
    /// <summary>Creates a test host with the catalog and branding clients replaced by fakes unless supplied, optionally setting environment, canonical sitemap origin and extra configuration. Outside Development it allows the <c>localhost</c> host and states that clients connect directly, unless the configuration supplies <c>AllowedHosts</c> or <c>Security:ForwardedHeaders:DirectClientConnections</c>. A supplied logger provider receives the application's logs.</summary>
    public static WebApplicationFactory<App> CreateFactory(
            IPublicCatalogApiClient? catalogApiClient = null,
            IBrandingApiClient? brandingApiClient = null,
            string? environment = null,
            string? canonicalOrigin = null,
            IReadOnlyDictionary<string, string?>? configuration = null,
            ILoggerProvider? loggerProvider = null)
    {
        var settings = configuration?.ToDictionary(static pair => pair.Key, static pair => pair.Value);
        if (canonicalOrigin is not null)
        {
            settings ??= [];
            settings[PublicSiteLinks.CanonicalOriginKey] = canonicalOrigin;
        }

        if (environment is not null && !string.Equals(environment, "Development", StringComparison.OrdinalIgnoreCase))
        {
            settings ??= [];
            // WHY: outside Development the host refuses to start without an explicit host list; the test server answers as localhost.
            settings.TryAdd("AllowedHosts", "localhost");
            // WHY: the host also refuses to start until it knows where the client address comes from; test clients connect directly.
            settings.TryAdd("Security:ForwardedHeaders:DirectClientConnections", bool.TrueString);
            foreach (var (key, value) in PrivacyTestConfiguration.OperatorProfile)
            {
                settings.TryAdd(key, value);
            }
        }

        return WebApplicationTestHost.Create<App>(
            environment,
            services =>
            {
                services.RemoveAll<IPublicCatalogApiClient>();
                services.RemoveAll<IBrandingApiClient>();
                services.AddSingleton(catalogApiClient ?? new FakePublicCatalogApiClient());
                services.AddSingleton(brandingApiClient ?? new FakeBrandingApiClient());
                if (loggerProvider is not null)
                {
                    services.AddSingleton(loggerProvider);
                }
            },
            configuration: settings);
    }

    /// <summary>Starts the host on first use and reads the schemes a service name may resolve to: whether every scheme is allowed, and the listed ones.</summary>
    public static (bool AllowAllSchemes, string[] AllowedSchemes) ReadServiceSchemes(WebApplicationFactory<App> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);

        var discovery = factory.Services.GetRequiredService<IOptions<ServiceDiscoveryOptions>>().Value;
        return (discovery.AllowAllSchemes, [.. discovery.AllowedSchemes]);
    }

    /// <summary>Runs the public web app as a <c>Production</c> process and returns its exit code and combined output; cancels and kills it after 30 seconds.</summary>
    public static async Task<(int ExitCode, string Output)> RunProductionStartup(string canonicalOrigin, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var result = await TestProcess.Run(
            "dotnet",
            AppContext.BaseDirectory,
            [
                typeof(App).Assembly.Location,
                "--environment=Production",
                "--urls=http://127.0.0.1:0",
                "--AllowedHosts=public.example.test",
                "--Security:ForwardedHeaders:DirectClientConnections=true",
                "--PublicWeb:Sitemap:CanonicalOrigin=" + canonicalOrigin,
                .. PrivacyTestConfiguration.OperatorProfile.Select(static setting => $"--{setting.Key}={setting.Value}")
            ],
            timeout.Token);
        return (result.ExitCode, result.StandardOutput + result.StandardError);
    }
}
