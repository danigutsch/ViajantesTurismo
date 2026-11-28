namespace ViajantesTurismo.Admin.Application.Staff;

/// <summary>Names the transaction lock that serializes staff directory changes and the active count they read.</summary>
internal static class StaffDirectoryLock
{
    /// <summary>The advisory lock key.</summary>
    public const string Key = "admin:staff-directory";
}
