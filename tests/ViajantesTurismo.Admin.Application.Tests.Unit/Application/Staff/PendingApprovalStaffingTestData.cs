using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Staff;

/// <summary>Builds staff directories whose second member leaves, for the pending-approval staffing tests.</summary>
internal static class PendingApprovalStaffingTestData
{
    /// <summary>Returns the staffing an hour after the payment scenario instant, once <c>reviewer</c> left <c>owner</c> alone.</summary>
    public static async Task<ActiveStaff> StaffingAfterTheReviewerLeft(CancellationToken ct)
    {
        var store = TwoMembers(PaymentScenario.Now.AddDays(-1));
        var later = PaymentScenario.Now.AddHours(1);
        DeactivateOthers(store, "owner", later);
        return await new StaffingReader(store, new FakeTimeProvider(later)).ForDecision("owner", ct);
    }

    /// <summary>Creates a directory with the active members <c>owner</c> and <c>reviewer</c>.</summary>
    public static InMemoryStaffDirectoryStore TwoMembers(DateTimeOffset registeredAt)
    {
        var store = new InMemoryStaffDirectoryStore();
        store.Add(StaffMember.RegisterInitial("owner", "Owner", registeredAt).Value);
        store.Add(StaffMember.Register(Guid.CreateVersion7(), "reviewer", "Reviewer", StaffRole.Admin, "owner", registeredAt, ActiveStaff.Of(["owner"])).Value);
        return store;
    }

    /// <summary>Deactivates every active member except the remaining one.</summary>
    public static void DeactivateOthers(InMemoryStaffDirectoryStore store, string remaining, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(store);
        foreach (var member in store.Members.Where(member => member.IsActive && member.SubjectId != remaining).ToArray())
        {
            var current = ActiveStaff.Of(store.Members.Where(item => item.IsActive).Select(item => item.SubjectId));
            if (member.Deactivate(StaffDeactivationReason.Other, remaining, at, current).IsFailure)
            {
                throw new InvalidOperationException("The synthetic member could not be deactivated.");
            }
        }
    }
}
