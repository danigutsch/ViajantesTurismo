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
    /// Gets a public content entry by key, with the entity tag that a change of it names.
    /// </summary>
    Task<HttpOutcome<PublicContentDto>> GetContent(string key, CancellationToken ct);

    /// <summary>
    /// Creates a public content entry, or updates it when <paramref name="entityTag"/> still identifies its stored version.
    /// </summary>
    /// <param name="key">The content key.</param>
    /// <param name="request">The values of the entry.</param>
    /// <param name="entityTag">The entity tag from the read that the edit started from, or null to create the entry.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <returns>
    /// The stored entry with its new entity tag. When a create finds this entry already stored, a conflict with its location. When the
    /// entry has another version than <paramref name="entityTag"/>, the status is 412. Nothing is stored in both cases.
    /// </returns>
    Task<HttpOutcome<PublicContentDto>> SaveContent(string key, UpsertPublicContentRequest request, string? entityTag, CancellationToken ct);
}
