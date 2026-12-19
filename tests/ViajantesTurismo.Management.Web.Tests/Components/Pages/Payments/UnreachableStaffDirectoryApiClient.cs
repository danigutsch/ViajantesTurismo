using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Payments;

/// <summary>A staff directory client whose every request fails with the given exception before any response.</summary>
/// <param name="failure">The exception each request throws.</param>
internal sealed class UnreachableStaffDirectoryApiClient(Exception failure) : IStaffDirectoryApiClient
{
    /// <inheritdoc />
    public Task<HttpOutcome> EnsureInitialMember(CancellationToken ct) => Task.FromException<HttpOutcome>(failure);

    /// <inheritdoc />
    public Task<HttpOutcome<GetStaffDirectoryDto>> Read(CancellationToken ct) => Task.FromException<HttpOutcome<GetStaffDirectoryDto>>(failure);

    /// <inheritdoc />
    public Task<HttpOutcome> Register(CreateStaffMemberDto request, CancellationToken ct) => Task.FromException<HttpOutcome>(failure);

    /// <inheritdoc />
    public Task<HttpOutcome> Deactivate(Guid memberId, DeactivateStaffMemberDto request, CancellationToken ct) => Task.FromException<HttpOutcome>(failure);

    /// <inheritdoc />
    public Task<HttpOutcome> ChangeRole(Guid memberId, ChangeStaffMemberRoleDto request, CancellationToken ct) => Task.FromException<HttpOutcome>(failure);
}
