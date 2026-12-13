using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>Database constraint and index names for travel documents, with the conflicts EF Core cannot report by unique rule.</summary>
internal static class TravelDocumentSchema
{
    /// <summary>The table of travel documents.</summary>
    public const string DocumentsTable = "TravelDocuments";
    /// <summary>The table of travel facts of document revisions.</summary>
    public const string RevisionsTable = "TravelDocumentRevisions";
    /// <summary>Check constraint name enforcing booking eligibility.</summary>
    public const string BookingEligibilityConstraint = "CK_TravelDocuments_BookingEligibility";
    /// <summary>Unique index name for one document per booking and document type.</summary>
    public const string BookingUniqueIndex = "UX_TravelDocuments_BookingId_Type";
    /// <summary>Unique index name for one document per tour and document type.</summary>
    public const string TourUniqueIndex = "UX_TravelDocuments_TourId_Type";
    /// <summary>Check constraint name requiring a document to belong to exactly one booking or tour.</summary>
    public const string SourceConstraint = "CK_TravelDocuments_BookingOrTour";
    /// <summary>The unique rule of a booking or tour and type, reported when two writers generate the same document.</summary>
    public const string SourceUniqueRule = "travel-document.source";

    /// <summary>Returns true when the exception wraps a booking eligibility check violation.</summary>
    public static bool IsBookingEligibilityConflict(DbUpdateException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.CheckViolation,
            ConstraintName: BookingEligibilityConstraint,
        };
    }
}
