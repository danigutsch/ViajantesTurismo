using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SharedKernel.ServiceDefaults;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.ServiceDefaults.Tests.Integration;

/// <summary>Runs an HTTP host on a loopback port with the application defaults, the API request limits and the maintenance policy.</summary>
internal sealed class ServiceDefaultsWebHost : IAsyncDisposable
{
    /// <summary>The path of an ordinary application endpoint.</summary>
    public const string WorkPath = "/work";

    /// <summary>The path of an endpoint that never answers and has a short request timeout.</summary>
    public const string SlowPath = "/slow";

    private const string PlannedMaintenanceCheck = "planned-maintenance";

    private readonly WebApplication _app;

    private ServiceDefaultsWebHost(WebApplication app)
    {
        _app = app;
    }

    /// <summary>Gets the readiness path of the host.</summary>
    public string HealthPath => _app.Services.GetRequiredService<ServiceDefaultsOptions>().HealthPath;

    /// <summary>Gets the liveness path of the host.</summary>
    public string AlivePath => _app.Services.GetRequiredService<ServiceDefaultsOptions>().AlivePath;

    /// <summary>Gets the Kestrel limits the host configured.</summary>
    public KestrelServerLimits Limits => _app.Services.GetRequiredService<IOptions<KestrelServerOptions>>().Value.Limits;

    /// <summary>Gets the timeout of the multipart upload policy, or <see langword="null" /> when it is not registered.</summary>
    public TimeSpan? MultipartUploadTimeout =>
        _app.Services.GetRequiredService<IOptions<RequestTimeoutOptions>>().Value.Policies
            .TryGetValue(ApiRequestLimits.MultipartUploadTimeoutPolicy, out var policy)
            ? policy.Timeout
            : null;

    /// <summary>Gets whether readiness includes the planned maintenance check.</summary>
    public bool HasPlannedMaintenanceCheck =>
        _app.Services.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations
            .Any(static registration => registration.Name == PlannedMaintenanceCheck);

    /// <summary>Starts the host with the given value of the maintenance switch.</summary>
    /// <param name="maintenance">The configured maintenance switch, or <see langword="null" /> when it is not configured.</param>
    /// <param name="browser">Whether the host serves a browser page.</param>
    /// <param name="ct">The cancellation token.</param>
    public static async Task<ServiceDefaultsWebHost> Start(string? maintenance, bool browser, CancellationToken ct)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.WebHost.ConfigureApiRequestLimits();
        builder.Configuration[HttpMaintenanceConfiguration.EnabledKey] = maintenance;
        HostDefaults.Add(builder);
        builder.Services.AddMultipartUploadTimeout();
        var enabled = builder.AddHttpMaintenanceReadiness();

        var app = builder.Build();
        app.UseHttpMaintenance(enabled, browser);
        app.UseApiRequestTimeouts();
        var options = app.Services.GetRequiredService<ServiceDefaultsOptions>();
        app.MapGet(options.HealthPath, static () => "ready");
        app.MapGet(options.AlivePath, static () => "alive");
        app.MapGet(WorkPath, static () => "working");
        app.MapGet(SlowPath, static async context => await Task.Delay(Timeout.Infinite, context.RequestAborted))
            .WithRequestTimeout(TimeSpan.FromMilliseconds(100));
        await app.StartAsync(ct);
        return new ServiceDefaultsWebHost(app);
    }

    /// <summary>Creates a client addressed at the port the host listens on.</summary>
    public HttpClient CreateClient() => new() { BaseAddress = new Uri(_app.Urls.Single()) };

    /// <summary>Runs the planned maintenance readiness check and returns its status.</summary>
    public async Task<HealthStatus> CheckPlannedMaintenance(CancellationToken ct)
    {
        var report = await _app.Services.GetRequiredService<HealthCheckService>()
            .CheckHealthAsync(static registration => registration.Name == PlannedMaintenanceCheck, ct);
        return report.Status;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync() => await _app.DisposeAsync();
}
