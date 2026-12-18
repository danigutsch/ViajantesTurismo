using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Staff;

/// <summary>Reads the staff directory for Admin display.</summary>
public interface IStaffDirectoryQuery
{
    /// <summary>Reads every member and the count of active approvers.</summary>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The directory.</returns>
    Task<GetStaffDirectoryDto> Read(CancellationToken ct);
}
