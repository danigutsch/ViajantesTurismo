using Microsoft.EntityFrameworkCore;
using Npgsql;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Infrastructure.Staff;

/// <summary>Names the Admin schema that holds the staff directory and its audit, with the conflict of its initial member.</summary>
internal static class StaffSchema
{
    /// <summary>The schema name.</summary>
    public const string Name = "staff";

    /// <summary>The staff member table.</summary>
    public const string MembersTable = "members";

    /// <summary>The append-only staff directory audit table.</summary>
    public const string DirectoryAuditTable = "directory_audit";

    private const string MembersPrimaryKey = "PK_members";

    /// <summary>Returns whether another writer created the initial member first.</summary>
    public static bool IsInitialMemberRace(DbUpdateException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: MembersPrimaryKey,
        }
            && exception.Entries.Any(static entry => entry.Entity is StaffMember member && member.Id == StaffMember.InitialMemberId);
    }
}
