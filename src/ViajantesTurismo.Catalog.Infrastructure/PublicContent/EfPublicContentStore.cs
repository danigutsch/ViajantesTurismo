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
    public async Task<Result> SaveContent(EditablePublicContent content, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);

        var existing = await dbContext.PublicContent
            .SingleOrDefaultAsync(current => current.ContentKey == content.ContentKey, ct)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            var replaced = existing.ReplaceWith(content);
            if (replaced.IsSuccess)
            {
                await dbContext.SaveChangesAsync(ct).ConfigureAwait(false);
            }

            return replaced;
        }

        if (await dbContext.PublicContent.AnyAsync(current => current.Id == content.Id, ct).ConfigureAwait(false))
        {
            return PublicContentErrors.KeyCannotChange();
        }

        dbContext.PublicContent.Add(content);
        try
        {
            await dbContext.SaveChangesTranslatingUniqueViolations(UniqueViolationParser, ct).ConfigureAwait(false);
            return Result.Ok();
        }
        catch (UniqueConstraintViolationException exception) when (exception.Rule == KeyRule)
        {
            return PublicContentErrors.KeyAlreadyUsed();
        }
        catch (DbUpdateException exception) when (CallerSentIds.IsRepeatedCreate(exception))
        {
            return CreationErrors.AlreadyCreated();
        }
    }
}
