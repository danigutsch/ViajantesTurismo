using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>Runs a competing change once, right before the first read of a table, so a reader meets it between two of its queries.</summary>
/// <param name="table">The table whose first read waits for the change.</param>
/// <param name="change">The competing change.</param>
internal sealed class BeforeFirstReadInterceptor(string table, Func<CancellationToken, Task> change) : DbCommandInterceptor
{
    private int changed;

    /// <inheritdoc />
    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.CommandText.Contains($"\"{table}\"", StringComparison.Ordinal) && Interlocked.Exchange(ref changed, 1) == 0)
        {
            await change(cancellationToken);
        }

        return result;
    }
}
