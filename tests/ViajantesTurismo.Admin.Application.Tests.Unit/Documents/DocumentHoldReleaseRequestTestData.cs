using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Builds hold release requests of <c>admin-0001</c> in named starting states.</summary>
internal static class DocumentHoldReleaseRequestTestData
{
    /// <summary>Gets a staff of one active admin, who decides a release alone.</summary>
    public static ActiveStaff Sole { get; } = ActiveStaff.Of(["admin-0001"]);

    /// <summary>Gets a staff of two active admins, who need each other to decide a release.</summary>
    public static ActiveStaff TwoStaff { get; } = ActiveStaff.Of(["admin-0001", "admin-0002"]);

    /// <summary>Creates a request that waits for the approval of a second admin.</summary>
    public static DocumentHoldReleaseRequest Pending(DateTimeOffset requestedAt) => Request(requestedAt, TwoStaff);

    /// <summary>Creates a request that a sole admin approved by making it.</summary>
    public static DocumentHoldReleaseRequest ApprovedBySoleAdmin(DateTimeOffset requestedAt) => Request(requestedAt, Sole);

    private static DocumentHoldReleaseRequest Request(DateTimeOffset requestedAt, ActiveStaff staff) => DocumentHoldReleaseRequest.Request(
        Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), "admin-0001", "reason.closed", requestedAt, staff).Value;
}
