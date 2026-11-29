using SharedKernel.AuditTrail;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Infrastructure.Privacy;

/// <summary>Stages data-subject request audit evidence in the current Admin save operation.</summary>
internal sealed class SubjectRequestAuditTrailSink : IAuditTrailSink<SubjectRequestAuditRecord>
{
    /// <inheritdoc />
    public ValueTask Append(SubjectRequestAuditRecord entry, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ct.ThrowIfCancellationRequested();

        if (CurrentSaveChangesDbContext.Current is not AdminWriteDbContext dbContext)
        {
            throw new InvalidOperationException("Data-subject request audit entries require the current AdminWriteDbContext SaveChanges operation.");
        }

        dbContext.SubjectRequestAuditRecords.Add(entry);
        return ValueTask.CompletedTask;
    }
}
