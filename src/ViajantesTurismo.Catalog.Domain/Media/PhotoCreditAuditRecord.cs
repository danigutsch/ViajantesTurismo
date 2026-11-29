using JetBrains.Annotations;
using SharedKernel.Results;

namespace ViajantesTurismo.Catalog.Domain.Media;

/// <summary>An immutable record of who changed a photo credit, how and when.</summary>
/// <remarks>
/// Audit records are retained when a credit is withdrawn or revised. They carry an opaque actor identifier and no
/// credit text, so they are not part of any public output.
/// </remarks>
public sealed class PhotoCreditAuditRecord
{
    private PhotoCreditAuditRecord(Guid imageId, PhotoCreditOperation operation, string actorId, DateTimeOffset occurredAt)
    {
        Id = Guid.CreateVersion7(occurredAt);
        ImageId = imageId;
        Operation = operation;
        ActorId = actorId;
        OccurredAt = occurredAt;
    }

    /// <summary>DO NOT USE. Required by Entity Framework Core for materialization.</summary>
    [UsedImplicitly]
    private PhotoCreditAuditRecord()
    {
        ActorId = string.Empty;
    }

    /// <summary>Gets the audit record identifier.</summary>
    public Guid Id
    {
        get; private init;
    }

    /// <summary>Gets the image whose credit changed.</summary>
    public Guid ImageId
    {
        get; private init;
    }

    /// <summary>Gets the audited operation.</summary>
    public PhotoCreditOperation Operation
    {
        get; private init;
    }

    /// <summary>Gets the opaque authenticated actor identifier.</summary>
    public string ActorId
    {
        get; private init;
    }

    /// <summary>Gets when the operation took place.</summary>
    public DateTimeOffset OccurredAt
    {
        get; private init;
    }

    /// <summary>Creates an audit record for a completed photo credit operation.</summary>
    /// <param name="imageId">The image whose credit changed.</param>
    /// <param name="operation">The completed operation.</param>
    /// <param name="actorId">The opaque authenticated actor identifier.</param>
    /// <param name="occurredAt">When the operation took place.</param>
    /// <returns>The audit record, or a validation failure for a missing or oversized actor.</returns>
    /// <exception cref="ArgumentException"><paramref name="imageId"/> is empty.</exception>
    public static Result<PhotoCreditAuditRecord> Create(Guid imageId, PhotoCreditOperation operation, string actorId, DateTimeOffset occurredAt)
    {
        if (imageId == Guid.Empty)
        {
            throw new ArgumentException("An audit record requires an image identifier.", nameof(imageId));
        }

        if (!Enum.IsDefined(operation))
        {
            throw new ArgumentOutOfRangeException(nameof(operation), operation, "The photo credit operation is not defined.");
        }

        return string.IsNullOrWhiteSpace(actorId) || actorId.Length > CatalogDomainLimits.MaxPhotoCreditActorIdLength
            ? PhotoCreditErrors.InvalidActor()
            : Result.Ok(new PhotoCreditAuditRecord(imageId, operation, actorId, occurredAt));
    }
}
