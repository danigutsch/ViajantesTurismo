using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ViajantesTurismo.AppHost.Tests.Management;

/// <summary>Records SQL reads and row limits for the real customer option query.</summary>
internal sealed class CustomerOptionQueryProbe : DbCommandInterceptor
{
    private static readonly string[] SensitiveColumns = ["Email", "Mobile", "Nationality"];

    private int _reads;
    private int _limitedReads;
    private int _sensitiveReads;

    /// <summary>Gets the number of read commands against the customer tables.</summary>
    internal int Reads => Volatile.Read(ref _reads);

    /// <summary>Gets the number of customer read commands that select an email address, a mobile number or a nationality.</summary>
    internal int SensitiveReads => Volatile.Read(ref _sensitiveReads);

    /// <summary>Gets the number of customer read commands with a database limit.</summary>
    internal int LimitedReads => Volatile.Read(ref _limitedReads);

    /// <inheritdoc />
    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        if (command.CommandText.Contains("\"Customers\"", StringComparison.Ordinal))
        {
            Interlocked.Increment(ref _reads);
            if (SensitiveColumns.Any(column => command.CommandText.Contains(column, StringComparison.Ordinal)))
            {
                Interlocked.Increment(ref _sensitiveReads);
            }

            if (command.CommandText.Contains("LIMIT", StringComparison.Ordinal))
            {
                Interlocked.Increment(ref _limitedReads);
            }
        }

        return await base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }
}
