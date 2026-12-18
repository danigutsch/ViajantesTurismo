namespace ViajantesTurismo.Admin.Domain.Staff;

/// <summary>Names an audited change to the staff directory.</summary>
public enum StaffDirectoryChange
{
    /// <summary>The first Admin became the initial active member of an empty directory.</summary>
    Initialized = 0,

    /// <summary>An Admin registered a new active member.</summary>
    Added = 1,

    /// <summary>An Admin deactivated a member, who no longer counts as active staff or, for an Admin, as an approver.</summary>
    Deactivated = 2,

    /// <summary>An Admin changed the role of an active member, which can add or remove an approver.</summary>
    RoleChanged = 3,
}
