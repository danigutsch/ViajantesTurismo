using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Documents.Holds;

/// <summary>Creates expected document hold failures. Messages are fixed text and never echo a request value.</summary>
public static class DocumentHoldErrors
{
    /// <summary>Returns a hold-not-found failure, also used for a hold that belongs to another lineage.</summary>
    public static Result HoldNotFound() => Result.NotFound(detail: "Hold was not found.");

    /// <summary>Returns a failure for releasing a hold that was already released.</summary>
    public static Result HoldAlreadyReleased() => Result.Conflict(detail: "The hold was already released.");

    /// <summary>Returns a failure for requesting the release of a hold whose release already awaits approval.</summary>
    public static Result ReleaseAlreadyRequested() => Result.Conflict(detail: "A release of this hold already awaits approval.");

    /// <summary>Returns a failure for approving a release that nobody requested.</summary>
    public static Result NoPendingRelease() => Result.Conflict(detail: "No release of this hold awaits approval.");

    /// <summary>Returns a validation failure for one hold field without echoing its value.</summary>
    /// <param name="field">The request field name.</param>
    public static Result InvalidField(string field) => Result.Invalid(
        detail: "The hold request is not valid.",
        field: field,
        message: "The value is not valid.");
}
