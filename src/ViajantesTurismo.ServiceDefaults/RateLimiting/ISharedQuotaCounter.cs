namespace ViajantesTurismo.ServiceDefaults.RateLimiting;

/// <summary>
/// Counts permits in fixed windows kept in a store that every replica of a host shares, so replicas enforce one allowance.
/// </summary>
/// <remarks>
/// The seam stays application-owned until SharedKernel provides a shared partition store; the policies, limits and routes stay in
/// each host. Implementations throw <see cref="SharedQuotaUnavailableException"/> when the store cannot answer.
/// </remarks>
public interface ISharedQuotaCounter
{
    /// <summary>
    /// Adds permits to the count of the key's current window, starting a window of the given length when none is open.
    /// </summary>
    /// <param name="key">The store key of one policy partition.</param>
    /// <param name="permits">The number of permits to add.</param>
    /// <param name="window">The length of a window.</param>
    /// <param name="ct">Cancels the wait for the store.</param>
    /// <returns>The window's count including these permits, and the time until the window resets.</returns>
    /// <exception cref="SharedQuotaUnavailableException">The store did not answer.</exception>
    ValueTask<SharedQuotaCount> Increment(string key, int permits, TimeSpan window, CancellationToken ct);
}
