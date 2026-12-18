namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>The staff directory and the count of active approvers that staffing-aware controls use.</summary>
public sealed record GetStaffDirectoryDto
{
    /// <summary>Gets the number of active Admins, which are the only members that can approve. Operators and Readers never count.</summary>
    public required int ActiveApproverCount
    {
        get; init;
    }

    /// <summary>Gets whether two-person controls currently require a second, distinct active Admin.</summary>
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
