using Npgsql;

namespace ViajantesTurismo.Admin.Infrastructure.Staff;

/// <summary>
/// Recognizes a transaction that lost a race to write the staff directory, such as two first uses that both create the
/// initial member. The directory is append-only, so a new attempt reads the committed members and decides again.
/// </summary>
internal static class StaffDirectoryRace
{
    /// <summary>Returns whether the failure is a unique violation on the staff member table.</summary>
    /// <param name="exception">The failure that ended the transaction attempt.</param>
    /// <returns><see langword="true" /> when another transaction committed the conflicting member first.</returns>
    public static bool IsLost(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException
                {
                    SqlState: PostgresErrorCodes.UniqueViolation,
                    SchemaName: StaffSchema.Name,
                    TableName: StaffSchema.MembersTable,
                })
            {
                return true;
            }
        }

        return false;
    }
}
