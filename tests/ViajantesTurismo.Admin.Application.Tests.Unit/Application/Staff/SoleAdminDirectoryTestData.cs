using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Staff;

/// <summary>Builds staff directories in each state a sole Admin can be in.</summary>
internal static class SoleAdminDirectoryTestData
{
    /// <summary>Fills the directory for the state, with the member who left registered two days and deactivated one day before <paramref name="decisionAt" />.</summary>
    /// <param name="store">The directory to fill.</param>
    /// <param name="state">The state to build.</param>
    /// <param name="soleAdmin">The subject of the Admin who stays.</param>
    /// <param name="decisionAt">The instant of the decision under test.</param>
    public static void Fill(InMemoryStaffDirectoryStore store, SoleAdminDirectoryState state, string soleAdmin, DateTimeOffset decisionAt)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (state == SoleAdminDirectoryState.NotRegistered)
        {
            return;
        }

        var registeredAt = decisionAt.AddDays(-2);
        store.Add(StaffMember.RegisterInitial(soleAdmin, "Sole Admin", registeredAt).Value);
        if (state == SoleAdminDirectoryState.InitialMemberOnly)
        {
            return;
        }

        if (state == SoleAdminDirectoryState.OperatorAndReaderRegistered)
        {
            var approvers = ActiveStaff.Of([soleAdmin]);
            store.Add(StaffMember.Register(Guid.CreateVersion7(), "operator-0001", "Operator", StaffRole.Operator, soleAdmin, registeredAt, approvers).Value);
            store.Add(StaffMember.Register(Guid.CreateVersion7(), "reader-0001", "Reader", StaffRole.Reader, soleAdmin, registeredAt, approvers).Value);
            return;
        }

        var second = StaffMember.Register(Guid.CreateVersion7(), "member-who-cannot-act", "Second", StaffRole.Admin, soleAdmin, registeredAt, ActiveStaff.Of([soleAdmin])).Value;
        store.Add(second);
        var current = ActiveStaff.Of(store.Members.Where(member => member.IsActive && member.Role.CanApprove()).Select(member => member.SubjectId));
        if (second.Deactivate(StaffDeactivationReason.Other, soleAdmin, decisionAt.AddDays(-1), current).IsFailure)
        {
            throw new InvalidOperationException("The synthetic second member could not be deactivated.");
        }
    }

    /// <summary>Creates a directory in the state for a payment scenario whose decisions happen at the payment scenario instant.</summary>
    public static InMemoryStaffDirectoryStore ForPayments(SoleAdminDirectoryState state)
    {
        var store = new InMemoryStaffDirectoryStore();
        Fill(store, state, "owner", PaymentScenario.Now);
        return store;
    }
}
