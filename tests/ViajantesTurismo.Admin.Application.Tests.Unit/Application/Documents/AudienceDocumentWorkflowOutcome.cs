using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>What the review, approval and finalization steps of one document answered.</summary>
/// <param name="Reviewed">The answer to beginning the review.</param>
/// <param name="Approved">The answer to approving, or <see langword="null" /> when the review was refused.</param>
/// <param name="Finalized">The answer to finalizing, or <see langword="null" /> when an earlier step was refused.</param>
/// <param name="Artifact">The sealed HTML, or <see langword="null" /> when the document was not finalized.</param>
internal sealed record AudienceDocumentWorkflowOutcome(Result Reviewed, Result? Approved, Result? Finalized, string? Artifact)
{
    /// <summary>Checks that every step succeeded and returns the sealed HTML.</summary>
    public string ShouldHaveFinalized()
    {
        Reviewed.IsSuccess.ShouldBeTrue();
        Approved.ShouldNotBeNull().IsSuccess.ShouldBeTrue();
        Finalized.ShouldNotBeNull().IsSuccess.ShouldBeTrue();
        return Artifact.ShouldNotBeNull();
    }
}
