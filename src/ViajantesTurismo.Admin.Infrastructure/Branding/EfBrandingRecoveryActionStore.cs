using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Admin.Application.Branding;

namespace ViajantesTurismo.Admin.Infrastructure.Branding;

/// <summary>EF Core implementation of <see cref="IBrandingRecoveryActionStore" /> over the Admin write context.</summary>
/// <param name="dbContext">Write context whose command transaction also holds the audited recovery change.</param>
internal sealed class EfBrandingRecoveryActionStore(AdminWriteDbContext dbContext) : IBrandingRecoveryActionStore
{
    /// <inheritdoc />
    public async Task<BrandingRecoveryAction?> Find(Guid requestId, CancellationToken ct)
    {
        var record = await dbContext.Set<BrandingRecoveryActionRecord>()
            .AsNoTracking()
            .SingleOrDefaultAsync(action => action.RequestId == requestId, ct);
        return record?.ToAction();
    }

    /// <inheritdoc />
    public async Task Record(BrandingRecoveryAction action, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(action);

        dbContext.Set<BrandingRecoveryActionRecord>().Add(BrandingRecoveryActionRecord.From(action));
        await dbContext.SaveChangesAsync(ct);
    }
}
