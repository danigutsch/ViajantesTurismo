using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Creates expected document-lineage failures.</summary>
public static class DocumentLineageErrors
{
    /// <summary>Returns a failure when a caller supplied an empty lineage identifier.</summary>
    public static Result<DocumentLineage> LineageIdRequired() =>
        Result.Invalid(
            detail: "lineageId is required.",
            field: "lineageId",
            message: "lineageId is required.").ConvertError<DocumentLineage>();

    /// <summary>Returns a failure when the booking identifier is missing.</summary>
    public static Result<DocumentLineage> BookingIdRequired() =>
        Result.Invalid(
            detail: "bookingId is required.",
            field: "bookingId",
            message: "bookingId is required.").ConvertError<DocumentLineage>();

    /// <summary>Returns a failure when the tour identifier of a tour document is missing.</summary>
    public static Result<DocumentLineage> TourIdRequired() =>
        Result.Invalid(
            detail: "tourId is required.",
            field: "tourId",
            message: "tourId is required.").ConvertError<DocumentLineage>();

    /// <summary>Returns a failure when the document type is invalid.</summary>
    public static Result<DocumentLineage> InvalidDocumentType() =>
        Result.Invalid(
            detail: "documentType has an invalid value.",
            field: "documentType",
            message: "documentType has an invalid value.").ConvertError<DocumentLineage>();

    /// <summary>
    /// Returns a conflict when a restore could not reproduce the recorded finalization of a revision, so the revision must
    /// be regenerated instead of finalized with other content.
    /// </summary>
    public static Result RegenerationRequired() => Result.Conflict(
        detail: "The finalized artifact of this document revision was lost in a restore. Regenerate the document.");

    /// <summary>Returns a conflict when a revision would not advance finalization history.</summary>
    public static Result FinalizedRevisionMustAdvance(int revision, int highestFinalizedRevision) => Result.Conflict(
        detail: $"Document revision {revision} cannot finalize because revision {highestFinalizedRevision} has already finalized.");
}
