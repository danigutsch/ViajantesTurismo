using System.Diagnostics.Metrics;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Customers.Import;

/// <summary>Meter factory that scopes the meters it creates to itself, for telemetry exercised without a host.</summary>
internal sealed class StandaloneMeterFactory : IMeterFactory
{
    private readonly List<Meter> meters = [];

    /// <inheritdoc />
    public Meter Create(MeterOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Scope = this;
        var meter = new Meter(options);
        meters.Add(meter);
        return meter;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var meter in meters)
        {
            meter.Dispose();
        }
    }
}
