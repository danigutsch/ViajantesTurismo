using SharedKernel.HttpClients;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Contracts.Http;

/// <summary>Accesses the administrator workflow for a photo's public credit.</summary>
public interface ICatalogPhotoCreditsApiClient
{
    /// <summary>Gets a photo's recorded credit, review state and audit history, with the entity tag that a change has to name.</summary>
    Task<HttpOutcome<CatalogPhotoCreditReviewDto>> GetCredit(Guid imageId, CancellationToken ct);

    /// <summary>Records a photo's credit, or revises the recorded one. The credit stays private until approved and published.</summary>
    /// <param name="imageId">The credited photo.</param>
    /// <param name="credit">The credit fields.</param>
    /// <param name="entityTag">The entity tag of the credit that the caller changed, or null when the photo had none.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <returns>
    /// The stored credit with its new entity tag. A conflict with the location of the credit when the photo has one by now, and an
    /// unexpected status 412 when the credit has another version.
    /// </returns>
    Task<HttpOutcome<CatalogPhotoCreditReviewDto>> RecordCredit(Guid imageId, CatalogPhotoCreditDto credit, string? entityTag, CancellationToken ct);

    /// <summary>Approves the version of a photo's recorded credit that the entity tag names.</summary>
    Task<HttpOutcome<CatalogPhotoCreditReviewDto>> ApproveCredit(Guid imageId, string entityTag, CancellationToken ct);

    /// <summary>Publishes the version of a photo's approved credit that the entity tag names in the public Gallery.</summary>
    Task<HttpOutcome<CatalogPhotoCreditReviewDto>> PublishCredit(Guid imageId, string entityTag, CancellationToken ct);

    /// <summary>Withdraws the version of a photo's credit that the entity tag names from public output.</summary>
    Task<HttpOutcome<CatalogPhotoCreditReviewDto>> WithdrawCredit(Guid imageId, string entityTag, CancellationToken ct);
}
