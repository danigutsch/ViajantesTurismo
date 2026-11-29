using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting.Internal;
using SharedKernel.Testing.Logging;
using ViajantesTurismo.ServiceDefaults.RateLimiting;

namespace ViajantesTurismo.ServiceDefaults.Tests.RateLimiting;

/// <summary>Owns shared quota telemetry with a recording logger and collects the fallbacks it counts.</summary>
internal sealed class SharedQuotaTelemetryProbe : IDisposable
{
    private readonly ServiceProvider meters;
    private readonly MeterListener listener = new();
    private readonly ConcurrentQueue<string?> fallbackPolicies = new();
    private readonly SharedQuotaTelemetry telemetry;

    /// <summary>Creates the telemetry for a host in the given environment.</summary>
    public SharedQuotaTelemetryProbe(string environmentName = "Production")
    {
        meters = new ServiceCollection().AddMetrics().BuildServiceProvider();
        var meterFactory = meters.GetRequiredService<IMeterFactory>();
        telemetry = new SharedQuotaTelemetry(meterFactory, Logger, new HostingEnvironment { EnvironmentName = environmentName });
        listener.InstrumentPublished = (instrument, subscription) =>
        {
            if (ReferenceEquals(instrument.Meter.Scope, meterFactory))
            {
                subscription.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((_, _, tags, _) =>
        {
            foreach (var tag in tags)
            {
                if (tag.Key == SharedQuotaTelemetry.PolicyTag)
                {
                    fallbackPolicies.Enqueue(tag.Value as string);
                }
            }
        });
        listener.Start();
    }

    /// <summary>Gets the logger the telemetry writes to.</summary>
    public RecordingLogger<SharedQuotaTelemetry> Logger { get; } = new();

    /// <summary>Gets the telemetry under test.</summary>
    public SharedQuotaTelemetry Telemetry => telemetry;

    /// <summary>Gets the policy of each counted fallback, in order.</summary>
    public IReadOnlyList<string?> FallbackPolicies => [.. fallbackPolicies];

    /// <summary>Creates a limiter of the <c>visitors</c> policy that counts the visitor under the given store key.</summary>
    public SharedFixedWindowRateLimiter CreateLimiter(ISharedQuotaCounter counter, int permitLimit, string storeKey = "visitor") =>
        new("visitors", storeKey, permitLimit, TimeSpan.FromMinutes(1), counter, Telemetry);

    /// <inheritdoc />
    public void Dispose()
    {
        listener.Dispose();
        telemetry.Dispose();
        meters.Dispose();
    }
}
