using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>Counts the PostgreSQL reads that load the content of document revisions.</summary>
internal sealed class DocumentContentQueryProbe : DbCommandInterceptor
{
    private int reads;

    /// <summary>Gets the content reads observed so far.</summary>
    internal int Reads => Volatile.Read(ref reads);

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.CommandText.Contains("\"Payload\"", StringComparison.Ordinal))
        {
            Interlocked.Increment(ref reads);
        }

        return ValueTask.FromResult(result);
    }
}
