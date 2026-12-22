using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Staff;

/// <summary>Names the starting states of an in-memory staff directory.</summary>
internal static class StaffDirectoryStates
{
    /// <summary>Creates a directory of the signed-in test admin and a second admin, both active.</summary>
    public static InMemoryStaffDirectoryStore TwoActiveAdmins()
    {
        var staff = new InMemoryStaffDirectoryStore();
        var now = TimeProvider.System.GetUtcNow();
        staff.Add(StaffMember.RegisterInitial("test-user", "Admin", now).Value);
        staff.Add(StaffMember.Register(Guid.CreateVersion7(), "second-admin", "Second", StaffRole.Admin, "test-user", now, ActiveStaff.Of(["test-user"])).Value);
        return staff;
    }
}
