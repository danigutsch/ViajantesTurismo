using SharedKernel.Results;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Application.Media;

/// <summary>Stores photo credits and their append-only audit records.</summary>
public interface IPhotoCreditStore
{
    /// <summary>Gets the credit recorded for an image.</summary>
    /// <param name="imageId">The credited image.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The credit, or <see langword="null"/> when none is recorded.</returns>
    ValueTask<PhotoCredit?> GetCredit(Guid imageId, CancellationToken ct);

    /// <summary>Saves a credit change together with its audit record, so neither is stored without the other.</summary>
    /// <param name="credit">The changed credit.</param>
    /// <param name="auditRecord">The audit record of the change.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A success, or a conflict that stores nothing when another change of the credit was stored after this one was read.</returns>
    ValueTask<Result> Save(PhotoCredit credit, PhotoCreditAuditRecord auditRecord, CancellationToken ct);

    /// <summary>Lists the audit records of an image's credit, oldest first.</summary>
    /// <param name="imageId">The credited image.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The retained audit records.</returns>
    ValueTask<IReadOnlyList<PhotoCreditAuditRecord>> ListAudit(Guid imageId, CancellationToken ct);

    /// <summary>Gets the published credits of the given images.</summary>
    /// <param name="imageIds">The images to look up.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The published credits keyed by image; images without a published credit are absent.</returns>
    ValueTask<IReadOnlyDictionary<Guid, PhotoCredit>> ListPublished(IReadOnlyCollection<Guid> imageIds, CancellationToken ct);
}
