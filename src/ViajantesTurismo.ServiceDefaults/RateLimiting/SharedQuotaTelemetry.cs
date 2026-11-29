using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ViajantesTurismo.ServiceDefaults.RateLimiting;

/// <summary>
/// Reports how shared visitor quotas are enforced: a policy that stays process-local, each decision taken on the process-local
/// fallback while the shared store is unavailable, and the store's recovery.
/// </summary>
/// <remarks>
/// Each fallback is counted. The outage is logged once when it starts and once when the store answers again, with the policy and
/// the failure type only, so a long outage does not flood the logs and no store address or message is exported.
/// </remarks>
internal sealed partial class SharedQuotaTelemetry : IDisposable
{
    /// <summary>The meter of the shared quota signals.</summary>
    public const string MeterName = "ViajantesTurismo.RateLimiting";

    /// <summary>The counter of decisions taken on the process-local fallback.</summary>
    public const string FallbacksInstrumentName = "rate_limit.shared_quota.fallbacks";

    /// <summary>The tag that names the rate-limit policy.</summary>
    public const string PolicyTag = "rate_limit.policy";

    private readonly Meter meter;
    private readonly Counter<long> fallbacks;
    private readonly ILogger<SharedQuotaTelemetry> logger;
    private readonly LogLevel processLocalLevel;
    private readonly ConcurrentDictionary<string, byte> processLocalPolicies = new(StringComparer.Ordinal);
    private int unavailable;

    /// <summary>Creates the telemetry; a host outside Development warns when a policy has no shared store.</summary>
    public SharedQuotaTelemetry(IMeterFactory meterFactory, ILogger<SharedQuotaTelemetry> logger, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(meterFactory);
        ArgumentNullException.ThrowIfNull(environment);

        this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        processLocalLevel = environment.IsDevelopment() ? LogLevel.Information : LogLevel.Warning;
        meter = meterFactory.Create(MeterName);
        fallbacks = meter.CreateCounter<long>(
            FallbacksInstrumentName,
            unit: "{decision}",
            description: "Rate-limit decisions taken on the process-local allowance because the shared quota store did not answer.");
    }

    /// <summary>Reports once per policy that its allowance is enforced by each process alone.</summary>
    public void ProcessLocal(string policyName)
    {
        if (processLocalPolicies.TryAdd(policyName, 0))
        {
            LogProcessLocal(logger, processLocalLevel, policyName);
        }
    }

    /// <summary>Counts a decision taken on the process-local fallback and logs the start of an outage.</summary>
    public void Unavailable(string policyName, SharedQuotaUnavailableException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        fallbacks.Add(1, new KeyValuePair<string, object?>(PolicyTag, policyName));
        if (Interlocked.Exchange(ref unavailable, 1) == 0)
        {
            LogUnavailable(logger, policyName, (exception.InnerException ?? exception).GetType().Name);
        }
    }

    /// <summary>Logs the end of an outage when the shared store answers again.</summary>
    public void Answered(string policyName)
    {
        if (Volatile.Read(ref unavailable) == 1 && Interlocked.Exchange(ref unavailable, 0) == 1)
        {
            LogRestored(logger, policyName);
        }
    }

    /// <inheritdoc />
    public void Dispose() => meter.Dispose();

    [LoggerMessage(EventId = 1, Message = "Rate-limit policy {Policy} enforces its allowance in each process: no shared quota store is configured.")]
    private static partial void LogProcessLocal(ILogger logger, LogLevel level, string policy);

    [LoggerMessage(EventId = 2, Level = LogLevel.Warning,
        Message = "The shared quota store did not answer ({ErrorType}); rate-limit policy {Policy} uses the process-local allowance until it does.")]
    private static partial void LogUnavailable(ILogger logger, string policy, string errorType);

    [LoggerMessage(EventId = 3, Level = LogLevel.Information,
        Message = "The shared quota store answered again; rate-limit policy {Policy} uses the shared allowance.")]
    private static partial void LogRestored(ILogger logger, string policy);
}
