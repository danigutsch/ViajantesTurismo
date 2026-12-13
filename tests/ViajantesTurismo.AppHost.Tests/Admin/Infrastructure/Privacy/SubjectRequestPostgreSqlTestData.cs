using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Privacy;

/// <summary>Builds synthetic documents for the hosted data-subject request tests.</summary>
internal static class SubjectRequestPostgreSqlTestData
{
    /// <summary>Creates a document for the booking whose first revision is finalized and whose second is an unfinalized draft.</summary>
    /// <param name="createdAt">The creation instant.</param>
    /// <param name="bookingId">The source booking.</param>
    /// <param name="travelerCustomerIds">The travelers both revisions were generated for, or null for one synthetic traveler.</param>
    /// <returns>The document with no pending evidence.</returns>
    public static TravelDocument FinalizedDocumentWithDraft(DateTimeOffset createdAt, Guid bookingId, IReadOnlyList<Guid>? travelerCustomerIds = null)
    {
        var document = DocumentInfrastructureTestData.CreateDocument(createdAt, bookingId, travelerCustomerIds);
        var finalized = document.Latest().Id;
        _ = document.Finalized(finalized, "artifact"u8.ToArray(), createdAt);
        _ = document.Regenerated(finalized, createdAt, DocumentInfrastructureTestData.CreateDraft(bookingId, "2", travelerCustomerIds));
        return document;
    }
}
