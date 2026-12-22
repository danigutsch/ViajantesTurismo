using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Staff;

/// <summary>Composes the staff directory handlers over an in-memory store and a fixed clock.</summary>
internal sealed class StaffDirectoryHarness
{
    /// <summary>The synthetic subject of the installing Admin.</summary>
    public const string AdminId = "admin-0001";

    /// <summary>A synthetic subject of a second staff member.</summary>
    public const string SecondStaffId = "staff-0002";

    /// <summary>Creates the harness with an empty directory.</summary>
    public StaffDirectoryHarness()
    {
        Clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.Zero));
        Reader = new StaffingReader(Store, Clock);
        EnsureInitial = new EnsureInitialStaffMemberCommandHandler(Reader, UnitOfWork);
        Register = new RegisterStaffMemberCommandHandler(Store, Reader, Clock, UnitOfWork);
        Deactivate = new DeactivateStaffMemberCommandHandler(Store, Reader, Clock, UnitOfWork);
        ChangeRole = new ChangeStaffMemberRoleCommandHandler(Store, Reader, Clock, UnitOfWork);
    }

    /// <summary>A directory holding only the installing Admin, registered under the given display name.</summary>
    public static async Task<StaffDirectoryHarness> WithInitialAdmin(CancellationToken ct, string displayName = "Ana")
    {
        var harness = new StaffDirectoryHarness();
        _ = await harness.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(AdminId, displayName), ct);
        return harness;
    }

    /// <summary>Builds the command by which the installing Admin registers the second staff member under a new member identifier.</summary>
    public static RegisterStaffMemberCommand RegisterSecondMember(string displayName, StaffRole role, bool roleConfirmed) =>
        new(Guid.CreateVersion7(), SecondStaffId, displayName, role, roleConfirmed, AdminId);

    /// <summary>The installing Admin plus Bruno, an Operator that Admin registered.</summary>
    public static async Task<(StaffDirectoryHarness Harness, Guid MemberId)> WithOperator(CancellationToken ct)
    {
        var harness = await WithInitialAdmin(ct);
        var registered = await harness.Register.Handle(
            new RegisterStaffMemberCommand(Guid.CreateVersion7(), SecondStaffId, "Bruno", StaffRole.Operator, false, AdminId), ct);
        return (harness, registered.Value);
    }

    /// <summary>Gets the in-memory directory.</summary>
    public InMemoryStaffDirectoryStore Store { get; } = new();

    /// <summary>Gets the unit of work fake.</summary>
    public FakeUnitOfWork UnitOfWork { get; } = new();

    /// <summary>Gets the fixed clock.</summary>
    public FakeTimeProvider Clock
    {
        get;
    }

    /// <summary>Gets the reader controls use at decision time.</summary>
    public StaffingReader Reader
    {
        get;
    }

    /// <summary>Gets the initial-member handler.</summary>
    public EnsureInitialStaffMemberCommandHandler EnsureInitial
    {
        get;
    }

    /// <summary>Gets the registration handler.</summary>
    public RegisterStaffMemberCommandHandler Register
    {
        get;
    }

    /// <summary>Gets the deactivation handler.</summary>
    public DeactivateStaffMemberCommandHandler Deactivate
    {
        get;
    }

    /// <summary>Gets the role change handler.</summary>
    public ChangeStaffMemberRoleCommandHandler ChangeRole
    {
        get;
    }
}
