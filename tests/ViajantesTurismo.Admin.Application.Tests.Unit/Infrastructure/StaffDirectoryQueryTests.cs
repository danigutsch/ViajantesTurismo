using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Infrastructure.Staff;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

[SharedKernel.Testing.TestFocus(SharedKernel.Testing.TestFocus.CoreBehavior)]
public sealed class StaffDirectoryQueryTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task The_directory_lists_every_role_and_counts_only_active_admins_as_approvers()
    {
        // Arrange
        // WHY: the write context has no outbox configuration here, so keep both models out of EF Core's shared
        // in-memory model cache; otherwise later in-memory tests reuse a model without the outbox.
        var root = new InMemoryDatabaseRoot();
        var databaseName = Guid.CreateVersion7().ToString("N");
        await using var write = new AdminWriteDbContext(new DbContextOptionsBuilder<AdminWriteDbContext>()
            .UseInMemoryDatabase(databaseName, root).EnableServiceProviderCaching(false).Options);
        await using var read = new AdminReadDbContext(new DbContextOptionsBuilder<AdminReadDbContext>()
            .UseInMemoryDatabase(databaseName, root).UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking).EnableServiceProviderCaching(false).Options);
        var ct = TestContext.Current.CancellationToken;
        var approvers = ActiveStaff.Of(["admin-0001"]);
        var initial = StaffMember.RegisterInitial("admin-0001", "Ana", Now).Value;
        var operatorMember = StaffMember.Register(Guid.CreateVersion7(), "operator-0001", "Olga", StaffRole.Operator, "admin-0001", Now.AddMinutes(1), approvers).Value;
        var reader = StaffMember.Register(Guid.CreateVersion7(), "reader-0001", "Rui", StaffRole.Reader, "admin-0001", Now.AddMinutes(2), approvers).Value;
        var leaver = StaffMember.Register(Guid.CreateVersion7(), "admin-0002", "Bruno", StaffRole.Admin, "admin-0001", Now.AddMinutes(3), approvers).Value;
        _ = leaver.Deactivate(StaffDeactivationReason.Other, "admin-0001", Now.AddMinutes(4), ActiveStaff.Of(["admin-0001", "admin-0002"]));
        write.StaffDirectories.Add(StaffDirectory.Create());
        write.StaffMembers.AddRange(initial, operatorMember, reader, leaver);
        await write.SaveChangesAsync(ct);

        // Act
        var directory = await new StaffDirectoryQuery(read).Read(ct);

        // Assert
        directory.ActiveApproverCount.ShouldBe(1);
        directory.RequiresSecondPerson.ShouldBeFalse();
        directory.Members.Select(member => (member.SubjectId, member.Role, member.IsActive)).ShouldBe(
        [
            ("admin-0001", StaffRoleDto.Admin, true),
            ("operator-0001", StaffRoleDto.Operator, true),
            ("reader-0001", StaffRoleDto.Reader, true),
            ("admin-0002", StaffRoleDto.Admin, false),
        ]);
    }

    [Fact]
    public async Task Two_active_admins_require_a_second_person_whatever_other_roles_are_listed()
    {
        // Arrange
        // WHY: the write context has no outbox configuration here, so keep both models out of EF Core's shared
        // in-memory model cache; otherwise later in-memory tests reuse a model without the outbox.
        var root = new InMemoryDatabaseRoot();
        var databaseName = Guid.CreateVersion7().ToString("N");
        await using var write = new AdminWriteDbContext(new DbContextOptionsBuilder<AdminWriteDbContext>()
            .UseInMemoryDatabase(databaseName, root).EnableServiceProviderCaching(false).Options);
        await using var read = new AdminReadDbContext(new DbContextOptionsBuilder<AdminReadDbContext>()
            .UseInMemoryDatabase(databaseName, root).UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking).EnableServiceProviderCaching(false).Options);
        var ct = TestContext.Current.CancellationToken;
        var initial = StaffMember.RegisterInitial("admin-0001", "Ana", Now).Value;
        var second = StaffMember.Register(Guid.CreateVersion7(), "admin-0002", "Bruno", StaffRole.Admin, "admin-0001", Now.AddMinutes(1), ActiveStaff.Of(["admin-0001"])).Value;
        write.StaffDirectories.Add(StaffDirectory.Create());
        write.StaffMembers.AddRange(initial, second);
        await write.SaveChangesAsync(ct);

        // Act
        var directory = await new StaffDirectoryQuery(read).Read(ct);

        // Assert
        directory.ActiveApproverCount.ShouldBe(2);
        directory.RequiresSecondPerson.ShouldBeTrue();
    }
}
