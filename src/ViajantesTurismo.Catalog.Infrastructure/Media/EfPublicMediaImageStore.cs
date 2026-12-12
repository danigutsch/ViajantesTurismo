using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using SharedKernel.BuildingBlocks;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore.Npgsql;
using SharedKernel.Npgsql;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Infrastructure.Tours;

namespace ViajantesTurismo.Catalog.Infrastructure.Media;

/// <summary>
/// EF Core store for public media images, sanitizing text fields on write and read.
/// </summary>
/// <param name="dbContext">The Catalog context.</param>
/// <param name="placementIntents">The journal sharing the upload context.</param>
internal sealed class EfPublicMediaImageStore(
    CatalogDbContext dbContext, EfCatalogGalleryPlacementIntentStore? placementIntents = null) : IPublicMediaImageStore, IMediaImageUploadStore
{
    private static readonly NpgsqlUniqueViolationParser UniqueViolationParser = new();

    /// <inheritdoc />
    public async ValueTask<int> CountByTour(Guid catalogTourId, CancellationToken ct) =>
        await dbContext.PublicMediaImages
            .CountAsync(image => image.TourLinks.Any(link => link.CatalogTourId == catalogTourId), ct)
            .ConfigureAwait(false);

    /// <inheritdoc />
    public async ValueTask<IMediaImageUploadLease> Reserve(Guid imageId, string fingerprint, CancellationToken ct)
    {
        var transaction = await dbContext.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        try
        {
            var connection = (NpgsqlConnection)dbContext.Database.GetDbConnection();
            var npgsqlTransaction = (NpgsqlTransaction)transaction.GetDbTransaction();
            var key = PostgreSqlAdvisoryLockKey.FromUtf8Sha256BigEndian("catalog-image-upload:" + fingerprint);
            await PostgreSqlTransactionAdvisoryLock.Acquire(connection, npgsqlTransaction, key, ct).ConfigureAwait(false);

            var existing = await ReadImages()
                .AsSingleQuery()
                .Where(image => image.Id == imageId || EF.Property<string?>(image, PublicMediaImageSchema.UploadFingerprint) == fingerprint)
                .OrderByDescending(image => image.Id == imageId)
                .FirstOrDefaultAsync(ct)
                .ConfigureAwait(false);
            return new UploadLease(this, transaction, fingerprint, existing?.Copy());
        }
        catch
        {
            await transaction.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc />
    public async ValueTask Upsert(PublicMediaImage image, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(image);

        var sanitizedImage = image.Copy();

        try
        {
            await ReplaceImage(sanitizedImage, ct).ConfigureAwait(false);
        }
        catch (UniqueConstraintViolationException exception) when (exception.Rule == PublicMediaImageSchema.GalleryPlacementRule)
        {
            throw new MediaGalleryPlacementConflictException(
                "The tour gallery changed while the media image was being saved.",
                exception);
        }
    }

    private async Task ReplaceImage(PublicMediaImage image, CancellationToken ct)
    {
        var existing = await dbContext.PublicMediaImages
            .Include(current => current.ResponsiveVariants)
            .Include(current => current.TourLinks)
            .Include(current => current.AccessibilityTexts)
            .AsSplitQuery()
            .SingleOrDefaultAsync(current => current.Id == image.Id, ct)
            .ConfigureAwait(false);
        var fingerprint = existing is not null && MatchesUploadOrigin(existing, image)
            ? dbContext.Entry(existing).Property<string?>(PublicMediaImageSchema.UploadFingerprint).CurrentValue
            : null;

        if (existing is not null && dbContext.Database.IsRelational())
        {
            var transaction = await dbContext.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
            await using var _ = transaction.ConfigureAwait(false);
            dbContext.PublicMediaImages.Remove(existing);
            await dbContext.SaveChangesTranslatingUniqueViolations(UniqueViolationParser, ct).ConfigureAwait(false);
            AddImage(image, fingerprint);
            await dbContext.SaveChangesTranslatingUniqueViolations(UniqueViolationParser, ct).ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);
        }
        else
        {
            if (existing is not null)
            {
                dbContext.PublicMediaImages.Remove(existing);
                await dbContext.SaveChangesTranslatingUniqueViolations(UniqueViolationParser, ct).ConfigureAwait(false);
            }

            AddImage(image, fingerprint);
            await dbContext.SaveChangesTranslatingUniqueViolations(UniqueViolationParser, ct).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<PublicMediaImage?> GetImage(Guid imageId, CancellationToken ct)
    {
        var image = await ReadImages()
            .AsSplitQuery()
            .SingleOrDefaultAsync(current => current.Id == imageId, ct)
            .ConfigureAwait(false);

        return image?.Copy();
    }

    private IQueryable<PublicMediaImage> ReadImages() =>
        dbContext.PublicMediaImages
            .AsNoTracking()
            .Include(current => current.ResponsiveVariants)
            .Include(current => current.TourLinks)
            .Include(current => current.AccessibilityTexts);

    private void AddImage(PublicMediaImage image, string? fingerprint)
    {
        dbContext.PublicMediaImages.Add(image).Property<string?>(PublicMediaImageSchema.UploadFingerprint).CurrentValue = fingerprint;
    }

    private static bool MatchesUploadOrigin(PublicMediaImage current, PublicMediaImage updated) =>
        current.SourceObjectKey == updated.SourceObjectKey &&
        current.Checksum == updated.Checksum &&
        current.ContentType == updated.ContentType &&
        current.FileSizeBytes == updated.FileSizeBytes &&
        current.Dimensions == updated.Dimensions &&
        current.AltText == updated.AltText &&
        current.Caption == updated.Caption &&
        current.IsDecorative == updated.IsDecorative &&
        current.RequiresHumanReview == updated.RequiresHumanReview &&
        current.IsAiGenerated == updated.IsAiGenerated &&
        current.Tags.SequenceEqual(updated.Tags, StringComparer.Ordinal) &&
        current.TourLinks.Select(link => link.CatalogTourId).Order()
            .SequenceEqual(updated.TourLinks.Select(link => link.CatalogTourId).Order());

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<PublicMediaImage>> ListByTour(Guid catalogTourId, CancellationToken ct)
    {
        var images = await dbContext.PublicMediaImages
            .Include(image => image.ResponsiveVariants)
            .Include(image => image.TourLinks)
            .Include(image => image.AccessibilityTexts)
            .AsSplitQuery()
            .Where(image => image.TourLinks.Any(link => link.CatalogTourId == catalogTourId))
            .ToArrayAsync(ct)
            .ConfigureAwait(false);

        return
        [
            .. images
                .OrderByDescending(image => image.IsCoverForTour(catalogTourId))
                .ThenBy(image => image.GetDisplayOrderForTour(catalogTourId))
                .ThenBy(image => image.Id)
                .Select(image => image.CopyForTour(catalogTourId))
        ];
    }

    /// <inheritdoc />
    public async ValueTask<PublicMediaImage?> GetNextPendingReviewByTour(Guid catalogTourId, CancellationToken ct)
    {
        var image = await dbContext.PublicMediaImages
            .AsNoTracking()
            .Where(image => image.TourLinks.Any(link => link.CatalogTourId == catalogTourId))
            .Where(image => image.RequiresHumanReview || image.AccessibilityTexts.Any(text => text.RequiresHumanReview))
            .OrderByDescending(image => image.TourLinks.Any(link => link.CatalogTourId == catalogTourId && link.IsCover))
            .ThenBy(image => image.TourLinks.Where(link => link.CatalogTourId == catalogTourId)
                .Select(link => link.DisplayOrder).FirstOrDefault())
            .ThenBy(image => image.Id)
            .Include(image => image.ResponsiveVariants)
            .Include(image => image.TourLinks.Where(link => link.CatalogTourId == catalogTourId))
            .Include(image => image.AccessibilityTexts)
            .AsSingleQuery()
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);

        return image?.CopyForTour(catalogTourId);
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyDictionary<Guid, IReadOnlyList<PublicMediaImage>>> ListByTours(
        IReadOnlyCollection<Guid> catalogTourIds,
        CancellationToken ct)
    {
        var requestedIds = catalogTourIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (requestedIds.Length == 0)
        {
            return new Dictionary<Guid, IReadOnlyList<PublicMediaImage>>();
        }

        var images = await dbContext.PublicMediaImages
            .Include(image => image.ResponsiveVariants)
            .Include(image => image.TourLinks)
            .Include(image => image.AccessibilityTexts)
            .AsSplitQuery()
            .Where(image => image.TourLinks.Any(link => requestedIds.Contains(link.CatalogTourId)))
            .ToArrayAsync(ct)
            .ConfigureAwait(false);

        return requestedIds.ToDictionary(
            tourId => tourId,
            tourId => (IReadOnlyList<PublicMediaImage>)
            [
                .. images
                    .Where(image => image.BelongsToTour(tourId))
                    .OrderByDescending(image => image.IsCoverForTour(tourId))
                    .ThenBy(image => image.GetDisplayOrderForTour(tourId))
                    .ThenBy(image => image.Id)
                    .Select(image => image.CopyForTour(tourId))
            ]);
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<string>> ListReferencedObjectKeys(CancellationToken ct)
    {
        var sourceKeys = await dbContext.PublicMediaImages
            .AsNoTracking()
            .Select(image => image.SourceObjectKey)
            .ToArrayAsync(ct)
            .ConfigureAwait(false);

        var variantKeys = await dbContext.PublicMediaImages
            .AsNoTracking()
            .SelectMany(image => image.ResponsiveVariants.Select(variant => variant.ObjectKey))
            .ToArrayAsync(ct)
            .ConfigureAwait(false);

        return
        [
            .. sourceKeys
                .Concat(variantKeys)
                .Where(static key => !string.IsNullOrWhiteSpace(key))
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
        ];
    }

    private sealed class UploadLease(
        EfPublicMediaImageStore owner,
        IDbContextTransaction transaction,
        string fingerprint,
        PublicMediaImage? existingImage) : IMediaImageUploadLease
    {
        public PublicMediaImage? ExistingImage => existingImage;

        public async ValueTask DisposeAsync() => await transaction.DisposeAsync().ConfigureAwait(false);

        public async ValueTask Save(PublicMediaImage image, bool? canPublishGalleryPlacement, CancellationToken ct)
        {
            owner.AddImage(image.Copy(), fingerprint);
            try
            {
                if (canPublishGalleryPlacement is { } canPublish)
                {
                    await owner.StageUploadPlacements(image, canPublish, ct).ConfigureAwait(false);
                }

                await owner.SaveUploadChanges(ct).ConfigureAwait(false);
                await transaction.CommitAsync(ct).ConfigureAwait(false);
            }
            catch (UniqueConstraintViolationException exception) when (exception.Rule == PublicMediaImageSchema.GalleryPlacementRule)
            {
                throw new MediaGalleryPlacementConflictException(
                    "The tour gallery changed while the media image was being saved.",
                    exception);
            }
            catch (DbUpdateException exception) when (CallerSentIds.IsRepeatedCreate(exception))
            {
                throw new MediaImageAlreadyStoredException("An image with this identifier is already stored.", exception);
            }
        }
    }

    private async ValueTask StageUploadPlacements(PublicMediaImage image, bool canPublish, CancellationToken ct)
    {
        var journal = placementIntents ?? throw new InvalidOperationException("The upload's gallery journal is missing.");
        foreach (var link in image.TourLinks)
        {
            await journal.StageUpload(link.CatalogTourId, image.Id, canPublish, ct).ConfigureAwait(false);
        }
    }

    private async Task<int> SaveUploadChanges(CancellationToken ct) =>
        await dbContext.SaveChangesTranslatingUniqueViolations(UniqueViolationParser, ct).ConfigureAwait(false);
}
