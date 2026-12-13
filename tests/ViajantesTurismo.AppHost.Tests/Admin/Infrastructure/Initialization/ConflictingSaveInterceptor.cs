using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Initialization;

/// <summary>Fails the first saves with <see cref="DbUpdateException" />, like a concurrent writer that won the same rows.</summary>
/// <param name="failures">The number of saves that fail before saves pass through.</param>
internal sealed class ConflictingSaveInterceptor(int failures) : SaveChangesInterceptor
{
    /// <summary>The number of saves the initializer attempted.</summary>
    public int Attempts
    {
        get; private set;
    }

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Attempts++;
        return Attempts <= failures
            ? throw new DbUpdateException("Simulated conflicting development-data write.")
            : ValueTask.FromResult(result);
    }
}
