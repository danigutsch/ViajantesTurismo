using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Assertions on the manual review of a travel document revision.</summary>
internal static class TravelDocumentReviewAssertions
{
    /// <summary>Asserts that the revision still waits for its changes to be acknowledged.</summary>
    /// <param name="document">The document.</param>
    /// <param name="revisionId">The revision.</param>
    public static void ShouldRequireManualReview(this TravelDocument document, Guid revisionId) =>
        document.GetFacts(revisionId).ShouldNotBeNull().RequiresManualReview.ShouldBeTrue();

    /// <summary>Asserts that the revision waits for an acknowledgement of exactly these changes.</summary>
    /// <param name="document">The document.</param>
    /// <param name="revisionId">The revision.</param>
    /// <param name="reasons">The expected reasons.</param>
    public static void ShouldRequireManualReview(this TravelDocument document, Guid revisionId, DocumentManualReviewReasons reasons)
    {
        document.ShouldRequireManualReview(revisionId);
        document.GetFacts(revisionId).ShouldNotBeNull().ManualReviewReasons.ShouldBe(reasons);
    }

    /// <summary>Asserts that the revision waits for no acknowledgement.</summary>
    /// <param name="document">The document.</param>
    /// <param name="revisionId">The revision.</param>
    public static void ShouldNotRequireManualReview(this TravelDocument document, Guid revisionId) =>
        document.GetFacts(revisionId).ShouldNotBeNull().RequiresManualReview.ShouldBeFalse();
}
