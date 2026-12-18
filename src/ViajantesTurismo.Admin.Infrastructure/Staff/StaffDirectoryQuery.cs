using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Infrastructure.Staff;

/// <summary>Projects the staff directory from the no-tracking read context.</summary>
/// <param name="dbContext">The Admin read context.</param>
internal sealed class StaffDirectoryQuery(AdminReadDbContext dbContext) : IStaffDirectoryQuery
{
    /// <inheritdoc />
    public async Task<GetStaffDirectoryDto> Read(CancellationToken ct)
    {
        var members = await dbContext.StaffMembers
            .OrderByDescending(member => member.IsActive)
            .ThenBy(member => member.RegisteredAt)
            .ThenBy(member => member.Id)
            .Select(member => new GetStaffMemberDto
            {
                Id = member.Id,
                SubjectId = member.SubjectId,
                DisplayName = member.DisplayName,
                Role = StaffRoleMappings.Map(member.Role),
                IsActive = member.IsActive,
                RegisteredAt = member.RegisteredAt,
                DeactivatedAt = member.DeactivatedAt,
            })
            .ToListAsync(ct);
        var active = ActiveStaff.Of(members.Where(member => member.IsActive && member.Role == StaffRoleDto.Admin).Select(member => member.SubjectId));
        return new GetStaffDirectoryDto
        {
            ActiveApproverCount = active.Count,
            RequiresSecondPerson = active.RequiresSecondPerson,
            Members = members,
        };
    }
}
