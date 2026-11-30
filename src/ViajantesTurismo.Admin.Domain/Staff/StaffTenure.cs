namespace ViajantesTurismo.Admin.Domain.Staff;

/// <summary>The period during which a subject counted as active staff.</summary>
/// <param name="SubjectId">The authenticated opaque subject of the member.</param>
/// <param name="RegisteredAt">The UTC instant the member became active.</param>
/// <param name="DeactivatedAt">The UTC instant the member stopped being active, or <see langword="null" /> while active.</param>
public sealed record StaffTenure(string SubjectId, DateTimeOffset RegisteredAt, DateTimeOffset? DeactivatedAt)
{
    /// <summary>Gets whether the member is active.</summary>
    public bool IsActive => DeactivatedAt is null;

    /// <summary>Returns whether the member was active at an instant.</summary>
    /// <param name="at">The UTC instant.</param>
    /// <returns><see langword="true" /> when the member was registered by then and not yet deactivated.</returns>
    public bool Covers(DateTimeOffset at) => RegisteredAt <= at && (DeactivatedAt is null || DeactivatedAt > at);
}
