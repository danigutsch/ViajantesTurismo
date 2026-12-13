using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>Holds the first save that writes a booking until <see cref="Release" /> is called, before the save sends any statement.</summary>
internal sealed class BookingSavePauseInterceptor : SaveChangesInterceptor
{
    private readonly TaskCompletionSource reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource released = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completes when a command has read its booking and is about to save.</summary>
    public Task Reached => reached.Task;

    /// <summary>Lets the held save continue.</summary>
    public void Release() => released.TrySetResult();

    /// <inheritdoc />
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        if (eventData.Context!.ChangeTracker.Entries<Booking>().Any(static entry => entry.State != EntityState.Unchanged))
        {
            reached.TrySetResult();
            await released.Task.WaitAsync(cancellationToken);
        }

        return result;
    }
}
