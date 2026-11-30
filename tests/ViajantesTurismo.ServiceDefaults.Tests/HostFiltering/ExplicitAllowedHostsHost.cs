using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ViajantesTurismo.ServiceDefaults.HostFiltering;

namespace ViajantesTurismo.ServiceDefaults.Tests.HostFiltering;

/// <summary>Builds a web host that requires explicit allowed hosts and exposes the host filter it would start with.</summary>
internal sealed class ExplicitAllowedHostsHost : IAsyncDisposable
{
    private readonly WebApplication _application;

    /// <summary>Builds the host for an environment; a <see langword="null"/> setting is left out of configuration.</summary>
    public ExplicitAllowedHostsHost(string environment, string? allowedHosts, string? allowAnyHost = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.Configuration.Sources.Clear();
        Dictionary<string, string?> settings = [];
        if (allowedHosts is not null)
        {
            settings[ExplicitAllowedHostsExtensions.AllowedHostsKey] = allowedHosts;
        }

        if (allowAnyHost is not null)
        {
            settings[ExplicitAllowedHostsExtensions.AllowAnyHostKey] = allowAnyHost;
        }

        builder.Configuration.AddInMemoryCollection(settings);
        builder.RequireExplicitAllowedHosts();
        _application = builder.Build();
    }

    /// <summary>Reads the validated host names of the host filter, as startup does.</summary>
    public IReadOnlyList<string> ReadAllowedHosts() =>
        [.. _application.Services.GetRequiredService<IOptions<HostFilteringOptions>>().Value.AllowedHosts];

    /// <inheritdoc />
    public ValueTask DisposeAsync() => _application.DisposeAsync();
}
