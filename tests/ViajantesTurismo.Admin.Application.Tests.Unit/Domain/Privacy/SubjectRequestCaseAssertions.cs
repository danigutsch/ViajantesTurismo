using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Privacy;

/// <summary>Assertions on where a data-subject request case stands.</summary>
internal static class SubjectRequestCaseAssertions
{
    /// <summary>Asserts that the case was refused because of a disposition hold.</summary>
    public static void ShouldBeRefusedForHold(this SubjectRequestCase subjectCase)
    {
        subjectCase.Status.ShouldBe(SubjectRequestStatus.Refused);
        subjectCase.RefusalReason.ShouldBe(SubjectRequestRefusalReason.DispositionHold);
    }

    /// <summary>Asserts that the case holds no domain event and no unrecorded change.</summary>
    public static void ShouldHaveRecordedNothing(this SubjectRequestCase subjectCase)
    {
        subjectCase.GetDomainEvents().ShouldBeEmpty();
        subjectCase.TakeUnrecordedChanges().ShouldBeEmpty();
    }
}
