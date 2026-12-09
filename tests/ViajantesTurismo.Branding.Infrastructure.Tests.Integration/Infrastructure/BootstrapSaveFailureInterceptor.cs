using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ViajantesTurismo.Branding.Infrastructure.Tests.Integration.Infrastructure;

/// <summary>Fails the first save after it is armed, optionally letting another writer commit first.</summary>
internal sealed class BootstrapSaveFailureInterceptor : SaveChangesInterceptor
{
    private Func<Task>? beforeFailure;
    private bool armed;

    /// <summary>Makes the next save fail, after running the given competing write when there is one.</summary>
    public void Arm(Func<Task>? competingWrite = null)
    {
        beforeFailure = competingWrite;
        armed = true;
    }

    /// <inheritdoc />
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (!armed)
        {
            return result;
        }

        armed = false;
        if (beforeFailure is { } competingWrite)
        {
            await competingWrite();
        }

        throw new DbUpdateException("Simulated persistence failure while starting Branding revisions.");
    }
}
