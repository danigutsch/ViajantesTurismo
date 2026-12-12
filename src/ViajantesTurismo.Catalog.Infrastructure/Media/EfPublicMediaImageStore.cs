using Microsoft.EntityFrameworkCore;
using SharedKernel.BuildingBlocks;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore.Npgsql;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Application.Tours;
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
    public async ValueTask<PublicMediaImage?> FindExisting(Guid imageId, string fingerprint, CancellationToken ct)
    {
        var existing = await ReadImages()
            .AsSingleQuery()
            .Where(image => image.Id == imageId || EF.Property<string?>(image, PublicMediaImageSchema.UploadFingerprint) == fingerprint)
            .OrderByDescending(image => image.Id == imageId)
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
        return existing?.Copy();
    }

    /// <inheritdoc />
    public async ValueTask Add(PublicMediaImage image, string fingerprint, GalleryEditPermit? permit, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(image);

        AddImage(image.NextVersion(), fingerprint);
        if (permit is not null)
        {
            await StageUploadPlacements(image, permit.CanPublish, ct).ConfigureAwait(false);
            await RequireObservedPublications(permit, ct).ConfigureAwait(false);
        }

        await SaveChanges(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask<PublicMediaImage> Upsert(PublicMediaImage image, GalleryEditPermit permit, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(permit);

        var replacement = image.NextVersion();
        var existing = await dbContext.PublicMediaImages
            .Include(current => current.ResponsiveVariants)
            .Include(current => current.TourLinks)
            .Include(current => current.AccessibilityTexts)
            .AsSplitQuery()
            .SingleOrDefaultAsync(current => current.Id == image.Id, ct)
            .ConfigureAwait(false);
        await RequireObservedPublications(permit, ct).ConfigureAwait(false);
        if (existing is null)
        {
            if (image.Version > 0)
            {
                throw new MediaImageChangedException("The media image was deleted after it was read.");
            }

            AddImage(replacement, fingerprint: null);
            await SaveChanges(ct).ConfigureAwait(false);
            return replacement.Copy();
        }

        var stored = dbContext.Entry(existing);
        var fingerprint = MatchesUploadOrigin(existing, replacement)
            ? stored.Property<string?>(PublicMediaImageSchema.UploadFingerprint).CurrentValue
            : null;

        // The delete removes only the version that the caller read.
        stored.Property(current => current.Version).OriginalValue = image.Version;

        var transaction = await dbContext.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using var ownedTransaction = transaction.ConfigureAwait(false);
        dbContext.PublicMediaImages.Remove(existing);
        await SaveChanges(ct).ConfigureAwait(false);
        AddImage(replacement, fingerprint);
        await SaveChanges(ct).ConfigureAwait(false);
        await transaction.CommitAsync(ct).ConfigureAwait(false);
        return replacement.Copy();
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
        var added = dbContext.PublicMediaImages.Add(image);
        added.Property<string?>(PublicMediaImageSchema.UploadFingerprint).CurrentValue = fingerprint;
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

    private async ValueTask StageUploadPlacements(PublicMediaImage image, bool canPublish, CancellationToken ct)
    {
        var journal = placementIntents ?? throw new InvalidOperationException("The upload's gallery journal is missing.");
        foreach (var link in image.TourLinks)
        {
            await journal.StageUpload(link.CatalogTourId, image.Id, canPublish, ct).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Makes the next save update each tour of the permit on the condition that its publication is the one the permission
    /// check saw. The update also makes a concurrent publication wait until the photo is committed.
    /// </summary>
    private async ValueTask RequireObservedPublications(GalleryEditPermit permit, CancellationToken ct)
    {
        foreach (var tour in permit.Tours)
        {
            var streamId = CatalogTourStreamIds.FromAdminTourId(tour.AdminTourId).Value;
            var stream = await dbContext.CatalogTourStreams.SingleAsync(row => row.StreamId == streamId, ct).ConfigureAwait(false);
            var publication = dbContext.Entry(stream).Property(row => row.PublicationRevision);
            publication.OriginalValue = tour.Revision;
            publication.CurrentValue = tour.Revision;
            publication.IsModified = true;
        }
    }

    private async Task SaveChanges(CancellationToken ct)
    {
        try
        {
            _ = await dbContext.SaveChangesTranslatingConflicts(UniqueViolationParser, ct).ConfigureAwait(false);
        }
        catch (UniqueConstraintViolationException exception) when (exception.Rule == PublicMediaImageSchema.IdRule)
        {
            throw new MediaImageAlreadyStoredException("An image with this identifier is already stored.", exception);
        }
        catch (ConcurrencyConflictException exception) when (IsImageConflict(exception))
        {
            throw new MediaImageChangedException("The media image changed after it was read.", exception);
        }
        catch (Exception exception) when (exception is ConcurrencyConflictException or UniqueConstraintViolationException)
        {
            throw new MediaGalleryPlacementConflictException("The gallery changed while the media image was being saved.", exception);
        }
    }

    private static bool IsImageConflict(ConcurrencyConflictException exception) =>
        exception.InnerException is DbUpdateConcurrencyException conflict
        && conflict.Entries.Any(entry => entry.Entity
            is PublicMediaImage or MediaImageResponsiveVariant or MediaImageTourLink or PublicMediaImageAccessibilityText);
}
