using SharedKernel.Results;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Application.Media;

/// <summary>Records, approves, publishes and withdraws photo credits, auditing every change.</summary>
/// <remarks>
/// The API restricts these operations to administrators. One administrator may complete every step; the workflow
/// does not require a second reviewer. Each change is saved with its audit record, and withdrawal keeps the audit.
/// </remarks>
/// <param name="credits">The credit store.</param>
/// <param name="images">The image store, used to confirm the credited image exists.</param>
/// <param name="timeProvider">The clock for audit times.</param>
public sealed class PhotoCreditReviewService(IPhotoCreditStore credits, IPublicMediaImageStore images, TimeProvider timeProvider)
{
    /// <summary>Gets an image's credit with its audit history.</summary>
    /// <param name="imageId">The credited image.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The credit review, or not found when no credit is recorded.</returns>
    public async Task<Result<PhotoCreditReview>> Get(Guid imageId, CancellationToken ct)
    {
        var credit = await credits.GetCredit(imageId, ct).ConfigureAwait(false);
        return credit is null
            ? PhotoCreditErrors.NotRecorded().ConvertError<PhotoCreditReview>()
            : Result.Ok(new PhotoCreditReview(credit, await credits.ListAudit(imageId, ct).ConfigureAwait(false)));
    }

    /// <summary>Records or revises an image's credit. The credit is private until approved and published.</summary>
    /// <param name="imageId">The credited image.</param>
    /// <param name="fields">The reviewed credit fields.</param>
    /// <param name="actorId">The opaque identifier of the administrator.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The credit review, or a not-found or validation failure.</returns>
    public async Task<Result<PhotoCreditReview>> Record(Guid imageId, PhotoCreditFields fields, string actorId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(fields);

        if (imageId == Guid.Empty || await images.GetImage(imageId, ct).ConfigureAwait(false) is null)
        {
            return PhotoCreditErrors.ImageNotFound().ConvertError<PhotoCreditReview>();
        }

        var credit = await credits.GetCredit(imageId, ct).ConfigureAwait(false);
        if (credit is null)
        {
            var recorded = PhotoCredit.Record(imageId, fields);
            if (recorded.IsFailure)
            {
                return recorded.ConvertError<PhotoCredit, PhotoCreditReview>();
            }

            return await Change(recorded.Value, static _ => Result.Ok(), PhotoCreditOperation.Record, actorId, ct).ConfigureAwait(false);
        }

        return await Change(credit, current => current.Revise(fields), PhotoCreditOperation.Record, actorId, ct).ConfigureAwait(false);
    }

    /// <summary>Approves an image's recorded credit.</summary>
    /// <param name="imageId">The credited image.</param>
    /// <param name="actorId">The opaque identifier of the administrator.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The credit review, or a not-found or conflict failure.</returns>
    public async Task<Result<PhotoCreditReview>> Approve(Guid imageId, string actorId, CancellationToken ct) =>
        await Transition(imageId, credit => credit.Approve(), PhotoCreditOperation.Approve, actorId, ct);

    /// <summary>Publishes an image's approved credit.</summary>
    /// <param name="imageId">The credited image.</param>
    /// <param name="actorId">The opaque identifier of the administrator.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The credit review, or a not-found or conflict failure.</returns>
    public async Task<Result<PhotoCreditReview>> Publish(Guid imageId, string actorId, CancellationToken ct) =>
        await Transition(imageId, credit => credit.Publish(), PhotoCreditOperation.Publish, actorId, ct);

    /// <summary>Withdraws an image's credit from public output and keeps its audit history.</summary>
    /// <param name="imageId">The credited image.</param>
    /// <param name="actorId">The opaque identifier of the administrator.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The credit review, or a not-found or conflict failure.</returns>
    public async Task<Result<PhotoCreditReview>> Withdraw(Guid imageId, string actorId, CancellationToken ct) =>
        await Transition(imageId, credit => credit.Withdraw(), PhotoCreditOperation.Withdraw, actorId, ct);

    private async Task<Result<PhotoCreditReview>> Transition(
        Guid imageId, Func<PhotoCredit, Result> change, PhotoCreditOperation operation, string actorId, CancellationToken ct)
    {
        var credit = await credits.GetCredit(imageId, ct).ConfigureAwait(false);
        return credit is null
            ? PhotoCreditErrors.NotRecorded().ConvertError<PhotoCreditReview>()
            : await Change(credit, change, operation, actorId, ct).ConfigureAwait(false);
    }

    private async Task<Result<PhotoCreditReview>> Change(
        PhotoCredit credit, Func<PhotoCredit, Result> change, PhotoCreditOperation operation, string actorId, CancellationToken ct)
    {
        var audit = PhotoCreditAuditRecord.Create(credit.ImageId, operation, actorId, timeProvider.GetUtcNow());
        if (audit.IsFailure)
        {
            return audit.ConvertError<PhotoCreditAuditRecord, PhotoCreditReview>();
        }

        var changed = change(credit);
        if (changed.IsFailure)
        {
            return changed.ConvertError<PhotoCreditReview>();
        }

        await credits.Save(credit, audit.Value, ct).ConfigureAwait(false);
        return Result.Ok(new PhotoCreditReview(credit, await credits.ListAudit(credit.ImageId, ct).ConfigureAwait(false)));
    }
}
