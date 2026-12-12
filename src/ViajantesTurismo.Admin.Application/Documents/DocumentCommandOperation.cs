using SharedKernel.Idempotency;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Identifies one document operation: the caller's key with its scope, the template and the resource it works on.</summary>
/// <param name="Scope">The resource-specific operation scope.</param>
/// <param name="Key">The caller-supplied idempotency key.</param>
/// <param name="TemplateId">The requested template identifier.</param>
/// <param name="TemplateVersion">The requested template version.</param>
internal sealed record DocumentCommandOperation(IdempotencyScope Scope, IdempotencyKey Key, string TemplateId, string TemplateVersion)
{
    /// <summary>Gets the document the operation replaces, when it regenerates one.</summary>
    public Guid? DocumentId
    {
        get; init;
    }

    /// <summary>Gets the booking the operation documents, when it belongs to a booking.</summary>
    public Guid? BookingId
    {
        get; init;
    }

    /// <summary>Gets the tour the operation documents, when it belongs to a tour.</summary>
    public Guid? TourId
    {
        get; init;
    }
}
