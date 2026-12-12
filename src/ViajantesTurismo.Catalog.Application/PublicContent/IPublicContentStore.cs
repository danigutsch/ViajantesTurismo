using SharedKernel.Results;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Domain.PublicContent;

namespace ViajantesTurismo.Catalog.Application.PublicContent;

/// <summary>
/// Stores editable public content for Catalog management flows.
/// </summary>
public interface IPublicContentStore
{
    /// <summary>Lists one overview page of editable content without loading localized bodies.</summary>
    /// <param name="page">The optional one-based requested page.</param>
    /// <param name="ct">The cancellation token.</param>
    Task<PublicContentOverviewPageDto> ListOverviewPage(string? page, CancellationToken ct);

    /// <summary>
    /// Gets an editable public content entry by key.
    /// </summary>
    /// <param name="key">The stable content key.</param>
    /// <param name="ct">A token to cancel the operation.</param>
    /// <returns>The content entry, or <see langword="null" /> when missing.</returns>
    Task<EditablePublicContent?> GetContent(string key, CancellationToken ct);

    /// <summary>Gets an editable public-content entry by its validated identity.</summary>
    /// <param name="key">The canonical content key.</param>
    /// <param name="ct">A token to cancel the operation.</param>
    /// <returns>The content entry, or <see langword="null" /> when missing.</returns>
    async Task<EditablePublicContent?> GetContent(PublicContentKey key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(key);
        return await GetContent(key.Value, ct);
    }

    /// <summary>
    /// Saves an editable public content entry.
    /// </summary>
    /// <param name="content">The content entry to save.</param>
    /// <param name="ct">A token to cancel the operation.</param>
    /// <returns>Success, or a conflict when the key or the identifier belongs to another entry.</returns>
    Task<Result> SaveContent(EditablePublicContent content, CancellationToken ct);
}
