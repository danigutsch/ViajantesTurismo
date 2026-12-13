namespace ViajantesTurismo.Admin.Infrastructure.Staff;

/// <summary>Names the Admin schema that holds the staff directory and its audit.</summary>
internal static class StaffSchema
{
    /// <summary>The schema name.</summary>
    public const string Name = "staff";

    /// <summary>The table with the one row of the staff directory.</summary>
    public const string DirectoryTable = "directory";

    /// <summary>The staff member table.</summary>
    public const string MembersTable = "members";

    /// <summary>The append-only staff directory audit table.</summary>
    public const string DirectoryAuditTable = "directory_audit";
}
