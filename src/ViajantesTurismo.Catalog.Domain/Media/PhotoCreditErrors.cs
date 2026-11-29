using SharedKernel.Results;

namespace ViajantesTurismo.Catalog.Domain.Media;

/// <summary>Expected failures of the photo credit review workflow.</summary>
public static class PhotoCreditErrors
{
    /// <summary>Indicates that the supplied credit fields are invalid.</summary>
    /// <param name="errors">The field validation messages.</param>
    /// <returns>A validation result.</returns>
    public static Result<PhotoCredit> Invalid(IReadOnlyDictionary<string, string[]> errors) =>
        Result.Invalid<PhotoCredit>("Photo credit is invalid.", errors);

    /// <summary>Indicates that only a recorded credit can be approved.</summary>
    /// <returns>A conflict result.</returns>
    public static Result NotAwaitingApproval() => Result.Conflict("Only a recorded photo credit can be approved.");

    /// <summary>Indicates that only an approved credit can be published.</summary>
    /// <returns>A conflict result.</returns>
    public static Result NotApproved() => Result.Conflict("Only an approved photo credit can be published.");

    /// <summary>Indicates that the credit is already withdrawn.</summary>
    /// <returns>A conflict result.</returns>
    public static Result AlreadyWithdrawn() => Result.Conflict("The photo credit is already withdrawn.");

    /// <summary>Indicates that no credit is recorded for the image.</summary>
    /// <returns>A not-found result.</returns>
    public static Result NotRecorded() => Result.NotFound("No photo credit is recorded for this image.");

    /// <summary>Indicates that the image does not exist.</summary>
    /// <returns>A not-found result.</returns>
    public static Result ImageNotFound() => Result.NotFound("The image does not exist.");

    /// <summary>Indicates that the audit actor is missing or too long.</summary>
    /// <returns>A validation result.</returns>
    public static Result<PhotoCreditAuditRecord> InvalidActor() => Result.Invalid<PhotoCreditAuditRecord>(
        detail: "Photo credit audit records require an actor.",
        field: nameof(PhotoCreditAuditRecord.ActorId),
        message: $"The actor is required and cannot exceed {CatalogDomainLimits.MaxPhotoCreditActorIdLength} characters.");
}
