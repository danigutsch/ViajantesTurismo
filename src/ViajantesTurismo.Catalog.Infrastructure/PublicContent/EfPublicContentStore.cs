using Microsoft.EntityFrameworkCore;
using SharedKernel.BuildingBlocks;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore.Npgsql;
using SharedKernel.Results;
using ViajantesTurismo.Catalog.Application.PublicContent;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Domain;
using ViajantesTurismo.Catalog.Domain.PublicContent;

namespace ViajantesTurismo.Catalog.Infrastructure.PublicContent;

/// <summary>
/// EF Core store for editable public content.
/// </summary>
/// <param name="dbContext">The Catalog context.</param>
internal sealed class EfPublicContentStore(CatalogDbContext dbContext) : IPublicContentStore
{
    /// <summary>The unique rule of the primary key, reported when a first save is repeated with its own identifier.</summary>
    internal const string IdRule = "catalog.public-content-id";

    /// <summary>The unique rule of the content key.</summary>
    internal const string KeyRule = "catalog.public-content-key";

    private static readonly NpgsqlUniqueViolationParser UniqueViolationParser = new();

    /// <inheritdoc />
    public async Task<PublicContentOverviewPageDto> ListOverviewPage(string? page, CancellationToken ct)
    {
        var content = dbContext.PublicContent.AsNoTracking();
        var total = await content.CountAsync(ct).ConfigureAwait(false);
        var window = PageWindow.Create(page, PublicContentOverviewPageDto.ItemsPerPage, total);
        var rows = await content.OrderBy(entry => entry.ContentKey)
            .Skip(window.Skip)
            .Take(window.Take)
            .Select(entry => new { entry.ContentKey, entry.PublicationState })
            .ToArrayAsync(ct)
            .ConfigureAwait(false);
        var items = rows.Select(row => new PublicContentOverviewItemDto(row.ContentKey.Value, row.PublicationState.ToString()))
            .ToArray();
        return new PublicContentOverviewPageDto(items, Math.Max(total, items.Length));
    }

    /// <inheritdoc />
    public async Task<EditablePublicContent?> GetContent(string key, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var contentKey = PublicContentKey.Create(key);
        if (contentKey.IsFailure)
        {
            return null;
        }

        return await GetContent(contentKey.Value, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<EditablePublicContent?> GetContent(PublicContentKey key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(key);

        return await dbContext.PublicContent.SingleOrDefaultAsync(content => content.ContentKey == key, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Result> AddContent(EditablePublicContent content, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (await dbContext.PublicContent.AnyAsync(current => current.Id == content.Id, ct).ConfigureAwait(false))
        {
            return PublicContentErrors.KeyCannotChange();
        }

        dbContext.PublicContent.Add(content);
        return await dbContext.SaveChangesAsResult(
            UniqueViolationParser,
            static rule => rule == IdRule ? CreationErrors.AlreadyCreated() : PublicContentErrors.KeyAlreadyUsed(),
            ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Result> UpdateContent(EditablePublicContent content, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);

        try
        {
            await dbContext.SaveChangesTranslatingConflicts(UniqueViolationParser, ct).ConfigureAwait(false);
            return Result.Ok();
        }
        catch (ConcurrencyConflictException)
        {
            return PublicContentErrors.ChangedSinceRead();
        }
    }
}
