using ViajantesTurismo.Catalog.Application.Gallery;

namespace ViajantesTurismo.Catalog.Infrastructure.Tours;

/// <summary>Saves Gallery operations reads to the Catalog database.</summary>
/// <param name="database">The Catalog write context.</param>
/// <param name="timeProvider">The clock for audit times and identifiers.</param>
internal sealed class EfGalleryOperationsAccessAudit(CatalogDbContext database, TimeProvider timeProvider) : IGalleryOperationsAccessAudit
{
    /// <inheritdoc />
    public async ValueTask Record(GalleryOperationsAccessRecord record, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentException.ThrowIfNullOrWhiteSpace(record.ActorId);
        if (record.ActorId.Length > GalleryOperationsAccessAuditEntity.MaxActorIdLength)
        {
            throw new ArgumentException("The actor subject exceeds the audited length.", nameof(record));
        }

        var occurredAt = timeProvider.GetUtcNow();
        database.Set<GalleryOperationsAccessAuditEntity>().Add(new GalleryOperationsAccessAuditEntity
        {
            Id = Guid.CreateVersion7(occurredAt),
            Access = record.Access,
            ActorId = record.ActorId,
            CatalogTourId = record.CatalogTourId,
            Sequence = record.Sequence,
            WorkflowCorrelationId = record.WorkflowCorrelationId,
            Found = record.Found,
            OccurredAtUtc = occurredAt,
        });
        await database.SaveChangesAsync(ct).ConfigureAwait(false);
    }
}
