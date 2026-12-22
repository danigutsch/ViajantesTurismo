using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Privacy;

/// <summary>Named starting states for the tests of data-subject request cases.</summary>
internal static class SubjectRequestStartingStates
{
    /// <summary>A case for an erasure whose identity was verified and whose erasure the requester then requested, awaiting approval.</summary>
    /// <param name="requesterId">The member who requests the erasure.</param>
    /// <param name="requestedAt">The instant of the request.</param>
    /// <param name="activeStaff">The active staff the request is made against.</param>
    public static SubjectRequestCase ErasureRequested(string requesterId, DateTimeOffset requestedAt, ActiveStaff activeStaff)
    {
        var subjectCase = SubjectRequestTestData.Verified(SubjectRequestKind.Erasure);
        subjectCase.RequestErasure(requesterId, requestedAt, activeStaff).IsSuccess.ShouldBeTrue();
        return subjectCase;
    }
}
