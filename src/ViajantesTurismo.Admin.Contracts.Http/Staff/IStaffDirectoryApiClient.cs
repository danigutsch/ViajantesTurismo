using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>Manages the staff directory through the authenticated Admin API.</summary>
public interface IStaffDirectoryApiClient
{
    /// <summary>Registers the signed-in Admin as the initial member when the directory is empty.</summary>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The Admin API outcome.</returns>
    Task<HttpOutcome> EnsureInitialMember(CancellationToken ct);

    /// <summary>Reads every member and the active count.</summary>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The directory, or the failure outcome.</returns>
    Task<HttpOutcome<GetStaffDirectoryDto>> Read(CancellationToken ct);

    /// <summary>Registers a new active member.</summary>
    /// <param name="request">The member to register.</param>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The Admin API outcome. When the API already has a member with this identifier, a conflict with its location; it can differ from the request.</returns>
    Task<HttpOutcome> Register(CreateStaffMemberDto request, CancellationToken ct);

    /// <summary>Changes the role of an active member.</summary>
    /// <param name="memberId">The member whose role changes.</param>
    /// <param name="request">The new role and the confirmation that the person holds it at the identity provider.</param>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The Admin API outcome.</returns>
    Task<HttpOutcome> ChangeRole(Guid memberId, ChangeStaffMemberRoleDto request, CancellationToken ct);

    /// <summary>Deactivates a member.</summary>
    /// <param name="memberId">The member to deactivate.</param>
    /// <param name="request">Why the member is deactivated.</param>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The Admin API outcome.</returns>
    Task<HttpOutcome> Deactivate(Guid memberId, DeactivateStaffMemberDto request, CancellationToken ct);
}
