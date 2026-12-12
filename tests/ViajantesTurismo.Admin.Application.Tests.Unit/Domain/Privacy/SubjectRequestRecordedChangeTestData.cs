using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Privacy;

/// <summary>Builds the changes the disposition history records for a data-subject request case.</summary>
internal static class SubjectRequestRecordedChangeTestData
{
    /// <summary>Returns a recorded change of <paramref name="subjectCase" /> made by the first Admin.</summary>
    public static SubjectRequestRecordedChange For(SubjectRequestCase subjectCase, SubjectRequestAction action, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(subjectCase);

        return new SubjectRequestRecordedChange(
            subjectCase.Id, subjectCase.SubjectCustomerId, subjectCase.Kind, action, SubjectRequestTestData.AdminId, at);
    }

    /// <summary>Returns the recorded opening of a new case of the given kind.</summary>
    public static SubjectRequestRecordedChange Opening(SubjectRequestKind kind) => new(
        Guid.CreateVersion7(), Guid.CreateVersion7(), kind, SubjectRequestAction.Opened, SubjectRequestTestData.AdminId, SubjectRequestTestData.Now);

    /// <summary>Opens a case from its recorded opening.</summary>
    public static SubjectRequestCase Restored(SubjectRequestKind kind) => SubjectRequestCase.RestoreOpened(Opening(kind)).Value;

    /// <summary>Opens a case from its recorded opening and applies its recorded verification.</summary>
    public static SubjectRequestCase RestoredVerified(SubjectRequestKind kind)
    {
        var subjectCase = Restored(kind);
        subjectCase.Restore(For(subjectCase, SubjectRequestAction.IdentityVerified, SubjectRequestTestData.Now.AddMinutes(1)) with
        {
            VerificationMethod = IdentityVerificationMethod.KnownContactChannel,
        }).IsSuccess.ShouldBeTrue();
        return subjectCase;
    }

    /// <summary>Opens and verifies an erasure case from the history and applies its recorded erasure request.</summary>
    public static SubjectRequestCase RestoredAwaitingApproval(int activeStaffCount)
    {
        var subjectCase = RestoredVerified(SubjectRequestKind.Erasure);
        subjectCase.Restore(For(subjectCase, SubjectRequestAction.ErasureRequested, SubjectRequestTestData.Now.AddMinutes(2)) with
        {
            ActiveStaffCount = activeStaffCount,
        }).IsSuccess.ShouldBeTrue();
        return subjectCase;
    }
}
