using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Privacy;

/// <summary>Reads data-subject request cases for Admin display.</summary>
public interface ISubjectRequestQuery
{
    /// <summary>The number of most recent cases a list returns.</summary>
    public const int ListLimit = 200;

    /// <summary>Reads the most recent cases, newest first.</summary>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The cases.</returns>
    Task<GetSubjectRequestsDto> List(CancellationToken ct);

    /// <summary>Reads one case.</summary>
    /// <param name="id">The case identifier.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The case, or <see langword="null" /> when unknown.</returns>
    Task<GetSubjectRequestDto?> Find(Guid id, CancellationToken ct);
}
