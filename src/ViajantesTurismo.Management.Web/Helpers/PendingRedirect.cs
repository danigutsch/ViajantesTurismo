namespace ViajantesTurismo.Management.Web.Helpers;

/// <summary>The redirect that an edit page announces after a save. Staff can cancel it, and closing the page ends it.</summary>
internal sealed class PendingRedirect : IAsyncDisposable
{
    /// <summary>How long the page announces the redirect before it leaves.</summary>
    internal static readonly TimeSpan Delay = TimeSpan.FromSeconds(3);

    private CancellationTokenSource? _wait;
    private bool _closed;

    /// <summary>Gets whether the page waits to redirect.</summary>
    public bool IsPending
    {
        get; private set;
    }

    /// <summary>Gets whether staff chose to stay on the page.</summary>
    public bool IsCancelled
    {
        get; private set;
    }

    /// <summary>Announces the redirect and waits for it.</summary>
    /// <param name="clock">The clock that decides when the wait is over.</param>
    /// <returns><see langword="true"/> when the page may redirect; <see langword="false"/> when staff stayed or had already left the page.</returns>
    public async Task<bool> Wait(TimeProvider clock)
    {
        if (_closed)
        {
            return false;
        }

        _wait = new CancellationTokenSource();
        var stay = _wait.Token;
        IsPending = true;
        IsCancelled = false;
        try
        {
            await Task.Delay(Delay, clock, stay);
            return !stay.IsCancellationRequested;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        finally
        {
            await EndWait();
        }
    }

    /// <summary>Ends the wait and keeps staff on the page.</summary>
    public async Task Cancel()
    {
        IsPending = false;
        IsCancelled = true;
        await EndWait();
    }

    /// <summary>Forgets the last redirect before a new save.</summary>
    public void Reset()
    {
        IsPending = false;
        IsCancelled = false;
    }

    /// <summary>Ends the wait because the page closed; a later <see cref="Wait"/> does not redirect.</summary>
    public async ValueTask DisposeAsync()
    {
        _closed = true;
        await EndWait();
    }

    private async Task EndWait()
    {
        var wait = _wait;
        if (wait is null)
        {
            return;
        }

        _wait = null;
        await wait.CancelAsync();
        wait.Dispose();
    }
}
