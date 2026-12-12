namespace ViajantesTurismo.Management.Web.Tests.Infrastructure;

/// <summary>
/// A clock whose timers fire only when a test advances it, so delayed UI behavior runs without real waits.
/// </summary>
/// <remarks>
/// The shared <c>FakeTimeProvider</c> keeps real timers because hosted tests rely on them; this provider is for
/// component tests that need to control when a timer fires.
/// </remarks>
internal sealed class ManualTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    private readonly Lock _gate = new();
    private readonly List<ManualTimer> _timers = [];
    private DateTimeOffset _utcNow = utcNow;

    /// <summary>Creates the clock at a fixed instant.</summary>
    public ManualTimeProvider()
        : this(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero))
    {
    }

    /// <summary>Gets how many timers are scheduled and not yet disposed.</summary>
    public int ScheduledTimerCount
    {
        get
        {
            lock (_gate)
            {
                return _timers.Count(timer => timer.DueAt is not null);
            }
        }
    }

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow()
    {
        lock (_gate)
        {
            return _utcNow;
        }
    }

    /// <inheritdoc />
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var timer = new ManualTimer(this, callback, state);
        lock (_gate)
        {
            _timers.Add(timer);
        }

        timer.Change(dueTime, period);
        return timer;
    }

    /// <summary>Moves the clock forward and fires, in due order, every timer that falls due on the way.</summary>
    public void Advance(TimeSpan by)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(by, TimeSpan.Zero);
        DateTimeOffset target;
        lock (_gate)
        {
            target = _utcNow + by;
        }

        while (TakeNextDue(target) is { } due)
        {
            due.Fire();
        }

        lock (_gate)
        {
            _utcNow = target;
        }
    }

    /// <summary>Schedules a timer relative to the current instant; an infinite due time stops it.</summary>
    internal void Schedule(ManualTimer timer, TimeSpan dueTime, TimeSpan period)
    {
        lock (_gate)
        {
            timer.Period = period;
            timer.DueAt = dueTime == Timeout.InfiniteTimeSpan ? null : _utcNow + dueTime;
        }
    }

    /// <summary>Removes a disposed timer so it never fires.</summary>
    internal void Remove(ManualTimer timer)
    {
        lock (_gate)
        {
            _ = _timers.Remove(timer);
        }
    }

    private ManualTimer? TakeNextDue(DateTimeOffset target)
    {
        lock (_gate)
        {
            var next = _timers
                .Where(timer => timer.DueAt is { } dueAt && dueAt <= target)
                .MinBy(timer => timer.DueAt);
            if (next?.DueAt is not { } dueAt)
            {
                return null;
            }

            _utcNow = dueAt;
            next.DueAt = next.Period == Timeout.InfiniteTimeSpan || next.Period == TimeSpan.Zero
                ? null
                : dueAt + next.Period;
            return next;
        }
    }
}
