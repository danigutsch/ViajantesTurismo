using SharedKernel.AuditTrail;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Infrastructure.Staff;

/// <summary>Stages staff directory audit evidence in the current Admin save operation.</summary>
internal sealed class StaffDirectoryAuditTrailSink : IAuditTrailSink<StaffDirectoryAuditRecord>
{
    /// <inheritdoc />
    public ValueTask Append(StaffDirectoryAuditRecord entry, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ct.ThrowIfCancellationRequested();

        if (CurrentSaveChangesDbContext.Current is not AdminWriteDbContext dbContext)
        {
            throw new InvalidOperationException("Staff directory audit entries require the current AdminWriteDbContext SaveChanges operation.");
        }

        dbContext.StaffDirectoryAuditRecords.Add(entry);
        return ValueTask.CompletedTask;
    }
}
