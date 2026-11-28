using SharedKernel.HttpClients;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Contracts.Http;

/// <summary>Accesses the administrator workflow for a photo's public credit.</summary>
public interface ICatalogPhotoCreditsApiClient
{
    /// <summary>Gets a photo's recorded credit, review state and audit history.</summary>
    Task<HttpOutcome<CatalogPhotoCreditReviewDto>> GetCredit(Guid imageId, CancellationToken ct);

    /// <summary>Records or revises a photo's credit; the credit stays private until approved and published.</summary>
    Task<HttpOutcome<CatalogPhotoCreditReviewDto>> RecordCredit(Guid imageId, CatalogPhotoCreditDto credit, CancellationToken ct);

    /// <summary>Approves a photo's recorded credit.</summary>
    Task<HttpOutcome<CatalogPhotoCreditReviewDto>> ApproveCredit(Guid imageId, CancellationToken ct);

    /// <summary>Publishes a photo's approved credit in the public Gallery.</summary>
    Task<HttpOutcome<CatalogPhotoCreditReviewDto>> PublishCredit(Guid imageId, CancellationToken ct);

    /// <summary>Withdraws a photo's credit from public output.</summary>
    Task<HttpOutcome<CatalogPhotoCreditReviewDto>> WithdrawCredit(Guid imageId, CancellationToken ct);
}
