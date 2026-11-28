namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>The staff directory and the active count that staffing-aware controls use.</summary>
public sealed record GetStaffDirectoryDto
{
    /// <summary>Gets the number of active staff members.</summary>
    public required int ActiveStaffCount
    {
        get; init;
    }

    /// <summary>Gets whether two-person controls currently require a second, distinct active member.</summary>
    public required bool RequiresSecondPerson
    {
        get; init;
    }

    /// <summary>Gets every member, active members first, then by registration.</summary>
    public required IReadOnlyList<GetStaffMemberDto> Members
    {
        get; init;
    }
}
