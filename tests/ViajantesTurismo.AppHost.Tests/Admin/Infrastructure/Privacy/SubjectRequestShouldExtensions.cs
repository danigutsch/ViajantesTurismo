using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Privacy;

/// <summary>Assertions on a data-subject request case as the read model reports it.</summary>
internal static class SubjectRequestShouldExtensions
{
    /// <summary>Asserts that the case exists and was refused because a disposition hold covers the subject's documents.</summary>
    public static void ShouldBeRefusedForDispositionHold(this GetSubjectRequestDto? subjectCase)
    {
        var refused = subjectCase.ShouldNotBeNull();
        refused.Status.ShouldBe(nameof(SubjectRequestStatus.Refused));
        refused.RefusalReason.ShouldBe(nameof(SubjectRequestRefusalReason.DispositionHold));
    }

    /// <summary>Asserts that the erasure completed after it erased one draft revision and kept one finalized revision.</summary>
    public static void ShouldBeCompletedWithOneDraftErasedAndOneFinalizedKept(this GetSubjectRequestDto subjectCase)
    {
        ArgumentNullException.ThrowIfNull(subjectCase);

        subjectCase.Status.ShouldBe(nameof(SubjectRequestStatus.Completed));
        subjectCase.ErasedDraftRevisionCount.ShouldBe(1);
        subjectCase.RetainedFinalizedRevisionCount.ShouldBe(1);
    }
}
