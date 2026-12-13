using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Privacy;

/// <summary>Builds synthetic document lineages for the hosted data-subject request tests.</summary>
internal static class SubjectRequestPostgreSqlTestData
{
    /// <summary>Creates a lineage for the booking whose first revision is finalized and whose second is an unfinalized draft.</summary>
    /// <param name="createdAt">The UTC creation instant.</param>
    /// <param name="bookingId">The source booking.</param>
    /// <param name="travelerCustomerIds">The travelers both revisions were generated for, or null for one synthetic traveler.</param>
    /// <returns>The lineage with no pending events.</returns>
    public static DocumentLineage FinalizedLineageWithDraft(DateTime createdAt, Guid bookingId, IReadOnlyList<Guid>? travelerCustomerIds = null)
    {
        var lineage = DocumentDraftInfrastructureTestData.CreateLineage(createdAt, bookingId, travelerCustomerIds);
        var context = DocumentDraftInfrastructureTestData.CreateAuditContext();
        var first = lineage.Revisions.Single();
        if (lineage.BeginReview(first.Id, createdAt, context).IsFailure
            || lineage.Approve(first.Id, createdAt, context).IsFailure
            || lineage.Finalize(first.Id, "artifact"u8.ToArray(), createdAt, context, TestRenderer.Version).IsFailure
            || lineage.CreateRevision(first.Id, DocumentDraftInfrastructureTestData.CreateContent("2", travelerCustomerIds), createdAt, context).IsFailure)
        {
            throw new InvalidOperationException("The synthetic lineage could not be prepared.");
        }

        lineage.ClearDomainEvents();
        return lineage;
    }
}
