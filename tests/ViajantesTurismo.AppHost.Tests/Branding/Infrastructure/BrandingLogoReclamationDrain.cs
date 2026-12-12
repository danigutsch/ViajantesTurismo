using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ViajantesTurismo.AppHost.Tests.Branding.Infrastructure;

/// <summary>Records the rows each reclamation batch deleted and completes with them at the first empty batch.</summary>
internal sealed class BrandingLogoReclamationDrain : DbCommandInterceptor
{
    private readonly List<int> deletedRows = [];
    private readonly TaskCompletionSource<int[]> completed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Gets the deleted row count of every batch, in order, once a batch found nothing left to delete.</summary>
    internal Task<int[]> Completed => completed.Task;

    public override ValueTask<int> NonQueryExecutedAsync(
        DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (command.CommandText.Contains("DELETE FROM branding.\"BrandingLogos\"", StringComparison.Ordinal))
        {
            lock (deletedRows)
            {
                deletedRows.Add(result);
                if (result == 0)
                {
                    completed.TrySetResult([.. deletedRows]);
                }
            }
        }

        return ValueTask.FromResult(result);
    }
}
