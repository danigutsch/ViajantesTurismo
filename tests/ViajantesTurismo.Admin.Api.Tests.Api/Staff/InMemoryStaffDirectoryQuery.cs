using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Staff;

/// <summary>Projects the in-memory directory the same way the read context does.</summary>
internal sealed class InMemoryStaffDirectoryQuery(InMemoryStaffDirectoryStore store) : IStaffDirectoryQuery
{
    /// <inheritdoc />
    public Task<GetStaffDirectoryDto> Read(CancellationToken ct)
    {
        var active = ActiveStaff.Of(store.Members.Where(member => member.IsActive && member.Role.CanApprove()).Select(member => member.SubjectId));
        return Task.FromResult(new GetStaffDirectoryDto
        {
            ActiveApproverCount = active.Count,
            RequiresSecondPerson = active.RequiresSecondPerson,
            Members = [.. store.Members.Select(member => new GetStaffMemberDto
            {
                Id = member.Id,
                SubjectId = member.SubjectId,
                DisplayName = member.DisplayName,
                Role = StaffRoleMappings.Map(member.Role),
                IsActive = member.IsActive,
                RegisteredAt = member.RegisteredAt,
                DeactivatedAt = member.DeactivatedAt,
            })],
        });
    }
}
