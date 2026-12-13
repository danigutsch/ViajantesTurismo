using SharedKernel.Results;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Application.Media;

/// <summary>An edit of the stored photo version that the caller read and may change.</summary>
/// <param name="Image">The photo as it was read. The edit changes it before the save.</param>
/// <param name="Permit">The caller's permit to change the galleries of the photo.</param>
public sealed record MediaImageEdit(PublicMediaImage Image, GalleryEditPermit Permit)
{
    /// <summary>Returns the error of an edit that is based on an earlier version of the photo.</summary>
    /// <returns>A conflict result with the code <see cref="ResultErrorCodes.ConcurrencyConflict"/>.</returns>
    public static Result ChangedSinceRead() => Result.Conflict(
        detail: "This photo was changed after it was read. Read it again before you change it.",
        code: ResultErrorCodes.ConcurrencyConflict);

    /// <summary>Returns whether an edit failed because the photo changed, and not because its tour did.</summary>
    /// <param name="error">The error of the edit.</param>
    public static bool IsChangedSinceRead(ResultError? error) => error is not null && error.Equals(ChangedSinceRead().ErrorDetails);

    /// <summary>Saves the photo while the stored one is still the version that was read.</summary>
    /// <param name="store">The store that the photo was read from.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The stored photo with its new version, or a conflict when the photo or its tour changed.</returns>
    public async ValueTask<Result<PublicMediaImage>> SaveTo(IPublicMediaImageStore store, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(store);

        try
        {
            return Result.Ok(await store.Upsert(Image, Permit, ct).ConfigureAwait(false));
        }
        catch (MediaImageChangedException)
        {
            return ChangedSinceRead().ConvertError<PublicMediaImage>();
        }
        catch (MediaGalleryPlacementConflictException)
        {
            return Result.Conflict<PublicMediaImage>(
                detail: "The tour of this photo changed at the same moment, and nothing was saved. Send the same request again.",
                code: ResultErrorCodes.ConcurrencyConflict);
        }
    }
}
