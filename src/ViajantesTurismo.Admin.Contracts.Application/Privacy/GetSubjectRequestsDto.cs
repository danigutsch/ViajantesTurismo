namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Lists data-subject request cases, newest first.</summary>
public sealed record GetSubjectRequestsDto
{
    /// <summary>Gets the cases.</summary>
    public required IReadOnlyList<GetSubjectRequestDto> Items
    {
        get; init;
    }
}
