using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Infrastructure.Staff;

/// <summary>EF Core staff directory over the Admin write context.</summary>
/// <param name="dbContext">The write context that tracks and commits members.</param>
internal sealed class StaffDirectoryStore(AdminWriteDbContext dbContext) : IStaffDirectoryStore
{
    /// <inheritdoc />
    public Task<bool> HasMembers(CancellationToken ct) => dbContext.StaffMembers.AnyAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetActiveSubjectIds(CancellationToken ct) =>
        await dbContext.StaffMembers.AsNoTracking().Where(member => member.IsActive).Select(member => member.SubjectId).ToListAsync(ct);

    /// <inheritdoc />
    public Task<StaffMember?> GetById(Guid id, CancellationToken ct) =>
        dbContext.StaffMembers.SingleOrDefaultAsync(member => member.Id == id, ct);

    /// <inheritdoc />
    public Task<StaffMember?> FindBySubject(string subjectId, CancellationToken ct) =>
        dbContext.StaffMembers.SingleOrDefaultAsync(member => member.SubjectId == subjectId, ct);

    /// <inheritdoc />
    public void Add(StaffMember member) => dbContext.StaffMembers.Add(member);
}
