namespace ViajantesTurismo.Management.Web.Helpers;

/// <summary>
/// Waits before an automatic redirect and reports whether the user let it run.
/// </summary>
internal static class RedirectDelay
{
    /// <summary>
    /// Waits on the given clock for the delay to elapse.
    /// </summary>
    /// <param name="delay">The time to wait before the redirect.</param>
    /// <param name="timeProvider">The clock that decides when the delay has elapsed.</param>
    /// <param name="ct">The token the user cancels by choosing to stay on the page.</param>
    /// <returns><see langword="true"/> when the delay elapsed and was not canceled; <see langword="false"/> when the user canceled the redirect.</returns>
    public static async Task<bool> Elapsed(TimeSpan delay, TimeProvider timeProvider, CancellationToken ct)
    {
        try
        {
            await Task.Delay(delay, timeProvider, ct);
            return !ct.IsCancellationRequested;
        }
        catch (TaskCanceledException)
        {
            return false;
        }
    }
}
