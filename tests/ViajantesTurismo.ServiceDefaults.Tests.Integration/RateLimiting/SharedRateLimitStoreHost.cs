using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SharedKernel.AspNetCore.RateLimiting;
using ViajantesTurismo.ServiceDefaults.RateLimiting;

namespace ViajantesTurismo.ServiceDefaults.Tests.Integration.RateLimiting;

/// <summary>Builds a host with the shared rate-limit store registration and exposes what it registered.</summary>
internal sealed class SharedRateLimitStoreHost : IDisposable
{
    /// <summary>The connection name the hosts read, as Public Web and Catalog read the cache resource.</summary>
    public const string ConnectionName = "cache";

    private readonly IHost host;

    /// <summary>Builds the host, with a connection string for the store when one is given.</summary>
    public SharedRateLimitStoreHost(string? connectionString)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration[$"ConnectionStrings:{ConnectionName}"] = connectionString;
        builder.AddSharedRateLimitStore(ConnectionName);
        host = builder.Build();
    }

    /// <summary>Gets whether the host registered a shared fixed-window store.</summary>
    public bool HasSharedStore => host.Services.GetService<ISharedFixedWindowStore>() is not null;

    /// <summary>Gets the names of the registered health checks.</summary>
    public IReadOnlyList<string> HealthCheckNames =>
        [.. host.Services.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations.Select(registration => registration.Name)];

    /// <summary>Asks the registered store for one permit of the given key.</summary>
    public async ValueTask<SharedFixedWindowCount> Increment(string key, CancellationToken ct) =>
        await host.Services.GetRequiredService<ISharedFixedWindowStore>().Increment(key, 1, TimeSpan.FromMinutes(1), ct);

    /// <inheritdoc />
    public void Dispose() => host.Dispose();
}
