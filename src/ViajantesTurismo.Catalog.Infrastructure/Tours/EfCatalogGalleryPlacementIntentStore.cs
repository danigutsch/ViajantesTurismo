using Microsoft.EntityFrameworkCore;
using SharedKernel.BuildingBlocks;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore.Npgsql;
using SharedKernel.Messaging.IntegrationEvents;
using ViajantesTurismo.Catalog.Application.Gallery;
using ViajantesTurismo.Catalog.Contracts.IntegrationEvents.Tours;

namespace ViajantesTurismo.Catalog.Infrastructure.Tours;

/// <summary>Writes placement journal and wake-up rows through the same Catalog context.</summary>
internal sealed class EfCatalogGalleryPlacementIntentStore(
    CatalogDbContext dbContext, IIntegrationEventOutbox outbox, TimeProvider timeProvider) : ICatalogGalleryPlacementIntentStore
{
    /// <summary>The unique rule of the placement order of one tour.</summary>
    internal const string SequenceRule = "catalog.gallery-placement-sequence";

    private static readonly NpgsqlUniqueViolationParser UniqueViolationParser = new();

    /// <inheritdoc />
    public async ValueTask<bool> TryEnqueue(
        Guid catalogTourId, long sequence, IReadOnlyList<Guid> photoIds, Guid? coverId, bool canPublish, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(photoIds);

        await Stage(catalogTourId, sequence, photoIds, coverId, canPublish, appendsUploadedPhoto: false, ct).ConfigureAwait(false);
        try
        {
            await dbContext.SaveChangesTranslatingUniqueViolations(UniqueViolationParser, ct).ConfigureAwait(false);
            return true;
        }
        catch (UniqueConstraintViolationException exception) when (exception.Rule == SequenceRule)
        {
            dbContext.ChangeTracker.Clear();
            return false;
        }
    }

    /// <summary>Stages a photo and its wake-up at the next sequence, for the save that stores the uploaded photo.</summary>
    internal async ValueTask StageUpload(Guid catalogTourId, Guid photoId, bool canPublish, CancellationToken ct)
    {
        var accepted = await GetHighWatermark(catalogTourId, ct).ConfigureAwait(false);
        await Stage(catalogTourId, checked(accepted + 1), [photoId], coverId: null, canPublish, appendsUploadedPhoto: true, ct)
            .ConfigureAwait(false);
    }

    private async ValueTask Stage(Guid catalogTourId, long sequence, IReadOnlyList<Guid> photoIds, Guid? coverId, bool canPublish,
        bool appendsUploadedPhoto, CancellationToken ct)
    {
        var intentId = Guid.CreateVersion7();
        var acceptedAt = timeProvider.GetUtcNow();
        dbContext.Set<CatalogGalleryPlacementIntentEntity>().Add(new CatalogGalleryPlacementIntentEntity
        {
            Id = intentId,
            CatalogTourId = catalogTourId,
            Sequence = sequence,
            AcceptedAtUtc = acceptedAt,
            PhotoIds = [.. photoIds],
            CoverId = coverId,
            CanPublish = canPublish,
            AppendsUploadedPhoto = appendsUploadedPhoto
        });
        await outbox.Enqueue(new CatalogGalleryPlacementQueuedIntegrationEvent(intentId, acceptedAt, catalogTourId, sequence),
            workflowCorrelationId: intentId, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask<CatalogGalleryPlacementIntent?> GetIntent(Guid catalogTourId, long sequence, CancellationToken ct)
    {
        var row = await dbContext.Set<CatalogGalleryPlacementIntentEntity>().AsNoTracking()
            .SingleOrDefaultAsync(intent => intent.CatalogTourId == catalogTourId && intent.Sequence == sequence, ct)
            .ConfigureAwait(false);
        return row is null
            ? null
            : new CatalogGalleryPlacementIntent(
                row.Id, row.Sequence, Array.AsReadOnly(row.PhotoIds), row.CoverId, row.CanPublish, row.AppendsUploadedPhoto);
    }

    /// <inheritdoc />
    public async ValueTask<long> GetHighWatermark(Guid catalogTourId, CancellationToken ct) =>
        await dbContext.Set<CatalogGalleryPlacementIntentEntity>().Where(intent => intent.CatalogTourId == catalogTourId)
            .MaxAsync(intent => (long?)intent.Sequence, ct).ConfigureAwait(false) ?? 0;
}
