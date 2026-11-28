namespace ViajantesTurismo.Admin.Domain.Staff;

/// <summary>Defines the persisted limits of staff directory entries.</summary>
public static class StaffDirectoryLimits
{
    /// <summary>The maximum length of an authenticated opaque subject identifier.</summary>
    public const int MaxSubjectIdLength = 128;

    /// <summary>The maximum length of a staff display name.</summary>
    public const int MaxDisplayNameLength = AdminDomainLimits.MaxNameLength;
}
