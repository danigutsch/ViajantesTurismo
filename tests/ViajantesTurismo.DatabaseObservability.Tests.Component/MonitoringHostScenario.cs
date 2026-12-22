using Microsoft.Extensions.Hosting;
using SharedKernel.Observability.Npgsql;

namespace ViajantesTurismo.DatabaseObservability.Tests.Component;

/// <summary>Builds the service's host configuration from named starting states of the index-health monitoring settings.</summary>
internal sealed class MonitoringHostScenario
{
    private const string EnabledKey = "DatabaseObservability:PostgreSqlIndexHealth:Enabled";
    private const string PollingIntervalKey = "DatabaseObservability:PostgreSqlIndexHealth:PollingInterval";
    private const string CommandTimeoutKey = "DatabaseObservability:PostgreSqlIndexHealth:CommandTimeout";
    private const string AdminConnectionKey = "ConnectionStrings:admin-index-health";
    private const string CatalogConnectionKey = "ConnectionStrings:catalog-index-health";

    private readonly HostApplicationBuilder builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());

    private MonitoringHostScenario()
    {
    }

    /// <summary>Starts with no monitoring settings at all.</summary>
    public static MonitoringHostScenario WithoutSettings() => new();

    /// <summary>Starts with monitoring switched off.</summary>
    public static MonitoringHostScenario Disabled() => new MonitoringHostScenario().Set(EnabledKey, "false");

    /// <summary>Starts with monitoring switched on and no connection strings.</summary>
    public static MonitoringHostScenario EnabledWithoutConnectionStrings() => new MonitoringHostScenario().Set(EnabledKey, "true");

    /// <summary>Starts with monitoring switched on and a dedicated connection string for each database.</summary>
    public static MonitoringHostScenario EnabledWithDedicatedConnectionStrings() =>
        EnabledWithoutConnectionStrings().WithAdminConnectionString().WithCatalogConnectionString();

    /// <summary>Adds the dedicated Admin connection string.</summary>
    public MonitoringHostScenario WithAdminConnectionString() =>
        Set(AdminConnectionKey, "Host=localhost;Database=admin;Username=monitor;Password=test-only");

    /// <summary>Adds the dedicated Catalog connection string.</summary>
    public MonitoringHostScenario WithCatalogConnectionString() =>
        Set(CatalogConnectionKey, "Host=localhost;Database=catalog;Username=monitor;Password=test-only");

    /// <summary>Sets the polling interval.</summary>
    public MonitoringHostScenario WithPollingInterval(string interval) => Set(PollingIntervalKey, interval);

    /// <summary>Sets the command timeout.</summary>
    public MonitoringHostScenario WithCommandTimeout(string timeout) => Set(CommandTimeoutKey, timeout);

    /// <summary>Applies the service's host configuration to the builder.</summary>
    public void Configure() => DatabaseObservabilityHostConfiguration.Configure(builder);

    /// <summary>Gets the hosted services the configuration registered from the monitoring assembly.</summary>
    public IReadOnlyList<Type?> MonitoringRegistrations() =>
        [.. builder.Services
            .Where(descriptor => descriptor.ServiceType == typeof(IHostedService)
                && descriptor.ImplementationType?.Assembly == typeof(PostgreSqlIndexHealthTelemetry).Assembly)
            .Select(descriptor => descriptor.ImplementationType)];

    private MonitoringHostScenario Set(string key, string value)
    {
        builder.Configuration[key] = value;
        return this;
    }
}
