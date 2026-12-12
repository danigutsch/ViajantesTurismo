using SharedKernel.HttpClients;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Contracts.Http;

/// <summary>
/// HTTP client contract for public content management endpoints.
/// </summary>
public interface IPublicContentApiClient
{
    /// <summary>Reads one page of the Management content overview.</summary>
    /// <param name="page">The optional one-based requested page.</param>
    /// <param name="ct">The cancellation token.</param>
    Task<HttpOutcome<PublicContentOverviewPageDto>> GetContentPage(string? page, CancellationToken ct);

    /// <summary>
    /// Gets a public content entry by key.
    /// </summary>
    Task<HttpOutcome<PublicContentDto>> GetContent(string key, CancellationToken ct);

    /// <summary>
    /// Saves a public content entry. When another save of the same new entry was stored first, the outcome is a conflict with
    /// the location of that entry, and nothing of this save is stored.
    /// </summary>
    Task<HttpOutcome<PublicContentDto>> SaveContent(string key, UpsertPublicContentRequest request, CancellationToken ct);
}
