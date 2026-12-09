using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Infrastructure.Privacy;

/// <summary>EF Core data-subject request cases over the Admin write context.</summary>
/// <param name="dbContext">The write context that tracks and commits cases.</param>
internal sealed class SubjectRequestCaseStore(AdminWriteDbContext dbContext) : ISubjectRequestCaseStore
{
    /// <inheritdoc />
    public void Add(SubjectRequestCase subjectCase) => dbContext.SubjectRequestCases.Add(subjectCase);

    /// <inheritdoc />
    public async Task<SubjectRequestCase?> GetById(Guid id, CancellationToken ct) =>
        await dbContext.SubjectRequestCases.SingleOrDefaultAsync(subjectCase => subjectCase.Id == id, ct);
}
