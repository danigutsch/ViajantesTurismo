using System.Threading.RateLimiting;

namespace ViajantesTurismo.ServiceDefaults.RateLimiting;

/// <summary>
/// A fixed-window limiter of one policy partition whose count lives in the shared quota store, so every replica spends the same
/// allowance. While the store does not answer, the partition falls back to a process-local fixed window with the same limit.
/// </summary>
/// <remarks>
/// <para>
/// The decision needs a store round trip, so <see cref="AttemptAcquireCore"/> refuses without metadata: the ASP.NET Core
/// rate-limiting middleware then awaits <see cref="AcquireAsyncCore"/>. Other callers must use <c>AcquireAsync</c>. The middleware
/// therefore reports shared-quota requests in its queue metrics, although nothing waits in a queue.
/// </para>
/// <para>
/// The process-local window is replenished by the partitioned limiter, which also evicts the partition once its fallback window is
/// idle. The shared count survives eviction and process restarts until its window expires in the store.
/// </para>
/// </remarks>
internal sealed class SharedFixedWindowRateLimiter : ReplenishingRateLimiter
{
    private readonly string policyName;
    private readonly string storeKey;
    private readonly int permitLimit;
    private readonly TimeSpan window;
    private readonly ISharedQuotaCounter counter;
    private readonly SharedQuotaTelemetry telemetry;
    private readonly FixedWindowRateLimiter fallback;

    /// <summary>Creates the limiter of one partition.</summary>
    /// <param name="policyName">The application-owned policy name, reported with each fallback.</param>
    /// <param name="storeKey">The store key of the partition.</param>
    /// <param name="permitLimit">The permits each window allows.</param>
    /// <param name="window">The window length.</param>
    /// <param name="counter">The shared quota store.</param>
    /// <param name="telemetry">The shared quota telemetry.</param>
    public SharedFixedWindowRateLimiter(
        string policyName,
        string storeKey,
        int permitLimit,
        TimeSpan window,
        ISharedQuotaCounter counter,
        SharedQuotaTelemetry telemetry)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(policyName);
        ArgumentException.ThrowIfNullOrWhiteSpace(storeKey);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(permitLimit);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(window, TimeSpan.Zero);

        this.policyName = policyName;
        this.storeKey = storeKey;
        this.permitLimit = permitLimit;
        this.window = window;
        this.counter = counter ?? throw new ArgumentNullException(nameof(counter));
        this.telemetry = telemetry ?? throw new ArgumentNullException(nameof(telemetry));
        fallback = new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitLimit,
            Window = window,
            QueueLimit = 0,
            AutoReplenishment = false
        });
    }

    /// <inheritdoc />
    public override TimeSpan? IdleDuration => fallback.IdleDuration;

    /// <inheritdoc />
    public override bool IsAutoReplenishing => false;

    /// <inheritdoc />
    public override TimeSpan ReplenishmentPeriod => window;

    /// <inheritdoc />
    public override bool TryReplenish() => fallback.TryReplenish();

    /// <inheritdoc />
    public override RateLimiterStatistics? GetStatistics() => fallback.GetStatistics();

    /// <inheritdoc />
    protected override RateLimitLease AttemptAcquireCore(int permitCount) => SharedQuotaLease.Deferred;

    /// <inheritdoc />
    protected override async ValueTask<RateLimitLease> AcquireAsyncCore(int permitCount, CancellationToken cancellationToken)
    {
        SharedQuotaCount count;
        try
        {
            count = await counter.Increment(storeKey, permitCount, window, cancellationToken).ConfigureAwait(false);
        }
        catch (SharedQuotaUnavailableException exception)
        {
            telemetry.Unavailable(policyName, exception);
            return await fallback.AcquireAsync(permitCount, cancellationToken).ConfigureAwait(false);
        }

        telemetry.Answered(policyName);
        return count.Count <= permitLimit ? SharedQuotaLease.Admitted : new SharedQuotaLease(isAcquired: false, count.ResetsIn);
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            fallback.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        await fallback.DisposeAsync().ConfigureAwait(false);
        await base.DisposeAsyncCore().ConfigureAwait(false);
    }
}
