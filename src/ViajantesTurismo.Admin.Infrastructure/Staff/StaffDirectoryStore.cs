using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Infrastructure.Staff;

/// <summary>EF Core staff directory over the Admin write context.</summary>
/// <param name="dbContext">The write context that tracks and commits members.</param>
internal sealed class StaffDirectoryStore(AdminWriteDbContext dbContext) : IStaffDirectoryStore
{
    /// <inheritdoc />
    public async Task<StaffDirectory?> GetDirectory(CancellationToken ct) => await dbContext.StaffDirectories.SingleOrDefaultAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetActiveApproverSubjects(CancellationToken ct) =>
        await dbContext.StaffMembers.AsNoTracking()
            .Where(member => member.IsActive && member.Role == StaffRole.Admin)
            .Select(member => member.SubjectId)
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<StaffMember?> GetById(Guid id, CancellationToken ct) =>
        await dbContext.StaffMembers.SingleOrDefaultAsync(member => member.Id == id, ct);

    /// <inheritdoc />
    public async Task<StaffMember?> FindBySubject(string subjectId, CancellationToken ct) =>
        await dbContext.StaffMembers.SingleOrDefaultAsync(member => member.SubjectId == subjectId, ct);

    /// <inheritdoc />
    public void Add(StaffDirectory directory) => dbContext.StaffDirectories.Add(directory);

    /// <inheritdoc />
    public void Add(StaffMember member) => dbContext.StaffMembers.Add(member);
}
