using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Infrastructure.Staff;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

[SharedKernel.Testing.TestFocus(SharedKernel.Testing.TestFocus.CoreBehavior)]
public sealed class StaffDirectoryPersistenceTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Saving_directory_changes_stages_metadata_only_audit_evidence_in_the_same_save()
    {
        // Arrange
        await using var scope = AdminWriteDbContextTestFactory.CreateWithGeneratedIntegrationEventDispatcher();
        var ct = TestContext.Current.CancellationToken;
        var store = new StaffDirectoryStore(scope.DbContext);
        var initial = StaffMember.RegisterInitial("admin-0001", "Ana Private", Now).Value;
        var second = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno Private", StaffRole.Admin, "admin-0001", Now, ActiveStaff.Of(["admin-0001"])).Value;
        store.Add(StaffDirectory.Create());
        store.Add(initial);
        store.Add(second);

        // Act
        await scope.DbContext.SaveEntities(ct);
        var next = await scope.LeaseNextDbContext();
        var records = await next.StaffDirectoryAuditRecords.AsNoTracking().OrderBy(record => record.ActiveStaffCount).ToListAsync(ct);

        // Assert
        records.Select(record => (record.MemberId, record.Change, record.ActiveStaffCount)).ShouldBe(
        [
            (initial.Id, StaffDirectoryChange.Initialized, 1),
            (second.Id, StaffDirectoryChange.Added, 2),
        ]);
        records.ShouldAllSatisfy(record => record.ActorId.ShouldBe("admin-0001"));
        records.ShouldAllSatisfy(record => record.ToString().ShouldNotContain("Private", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_role_change_is_saved_with_the_member_and_audited_with_the_new_approver_count()
    {
        // Arrange
        await using var scope = AdminWriteDbContextTestFactory.CreateWithGeneratedIntegrationEventDispatcher();
        var ct = TestContext.Current.CancellationToken;
        var initial = StaffMember.RegisterInitial("admin-0001", "Ana", Now).Value;
        var second = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", StaffRole.Operator, "admin-0001", Now, ActiveStaff.Of(["admin-0001"])).Value;
        var writer = new StaffDirectoryStore(scope.DbContext);
        writer.Add(StaffDirectory.Create());
        writer.Add(initial);
        writer.Add(second);
        await scope.DbContext.SaveEntities(ct);
        var changeContext = await scope.LeaseNextDbContext();
        var changing = new StaffDirectoryStore(changeContext);
        _ = await changing.GetDirectory(ct);
        var loaded = await changing.GetById(second.Id, ct);
        var member = loaded.ShouldNotBeNull();
        member.ChangeRole(StaffRole.Admin, "admin-0001", Now.AddMinutes(1), ActiveStaff.Of(["admin-0001"])).IsSuccess.ShouldBeTrue();

        // Act
        await changeContext.SaveEntities(ct);
        var verifying = await scope.LeaseNextDbContext();
        var saved = await new StaffDirectoryStore(verifying).GetById(second.Id, ct);
        var audit = await verifying.StaffDirectoryAuditRecords.AsNoTracking().Where(record => record.Change == StaffDirectoryChange.RoleChanged).ToListAsync(ct);

        // Assert
        saved.ShouldNotBeNull().Role.ShouldBe(StaffRole.Admin);
        audit.ShouldHaveSingleItem().ActiveStaffCount.ShouldBe(2);
    }

    [Fact]
    public async Task A_deactivation_is_audited_with_its_reason_code_and_other_changes_carry_none()
    {
        // Arrange
        await using var scope = AdminWriteDbContextTestFactory.CreateWithGeneratedIntegrationEventDispatcher();
        var ct = TestContext.Current.CancellationToken;
        var initial = StaffMember.RegisterInitial("admin-0001", "Ana", Now).Value;
        var leaver = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", StaffRole.Operator, "admin-0001", Now, ActiveStaff.Of(["admin-0001"])).Value;
        _ = leaver.Deactivate(StaffDeactivationReason.SecurityConcern, "admin-0001", Now.AddMinutes(1), ActiveStaff.Of(["admin-0001"]));
        var writer = new StaffDirectoryStore(scope.DbContext);
        writer.Add(StaffDirectory.Create());
        writer.Add(initial);
        writer.Add(leaver);

        // Act
        await scope.DbContext.SaveEntities(ct);
        var next = await scope.LeaseNextDbContext();
        var records = await next.StaffDirectoryAuditRecords.AsNoTracking().ToListAsync(ct);

        // Assert
        records.Where(record => record.Change == StaffDirectoryChange.Deactivated).ShouldHaveSingleItem().DeactivationReason.ShouldBe(StaffDeactivationReason.SecurityConcern);
        records.Where(record => record.Change != StaffDirectoryChange.Deactivated).ShouldAllSatisfy(record => record.DeactivationReason.ShouldBeNull());
    }

    [Fact]
    public async Task A_saved_member_is_found_by_ID_and_by_subject_including_after_deactivation()
    {
        // Arrange
        await using var scope = AdminWriteDbContextTestFactory.CreateWithGeneratedIntegrationEventDispatcher();
        var ct = TestContext.Current.CancellationToken;
        var initial = StaffMember.RegisterInitial("admin-0001", "Ana", Now).Value;
        var second = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", StaffRole.Admin, "admin-0001", Now, ActiveStaff.Of(["admin-0001"])).Value;
        _ = second.Deactivate(StaffDeactivationReason.Other, "admin-0001", Now.AddMinutes(1), ActiveStaff.Of(["admin-0001", "staff-0002"]));
        var writer = new StaffDirectoryStore(scope.DbContext);
        writer.Add(StaffDirectory.Create());
        writer.Add(initial);
        writer.Add(second);
        await scope.DbContext.SaveEntities(ct);
        var store = new StaffDirectoryStore(await scope.LeaseNextDbContext());

        // Act
        var byId = await store.GetById(second.Id, ct);
        var bySubject = await store.FindBySubject("staff-0002", ct);
        var unknown = await store.FindBySubject("staff-0003", ct);
        var activeSubjects = await store.GetActiveApproverSubjects(ct);

        // Assert
        byId.ShouldNotBeNull().IsActive.ShouldBeFalse();
        bySubject.ShouldNotBeNull().Id.ShouldBe(second.Id);
        unknown.ShouldBeNull();
        activeSubjects.ShouldBe(["admin-0001"]);
    }

    [Fact]
    public async Task Roles_are_saved_and_only_active_admins_are_returned_as_approvers()
    {
        // Arrange
        await using var scope = AdminWriteDbContextTestFactory.CreateWithGeneratedIntegrationEventDispatcher();
        var ct = TestContext.Current.CancellationToken;
        var initial = StaffMember.RegisterInitial("admin-0001", "Ana", Now).Value;
        var approvers = ActiveStaff.Of(["admin-0001"]);
        var operatorMember = StaffMember.Register(Guid.CreateVersion7(), "operator-0001", "Olga", StaffRole.Operator, "admin-0001", Now, approvers).Value;
        var reader = StaffMember.Register(Guid.CreateVersion7(), "reader-0001", "Rui", StaffRole.Reader, "admin-0001", Now, approvers).Value;
        var leaver = StaffMember.Register(Guid.CreateVersion7(), "admin-0002", "Bruno", StaffRole.Admin, "admin-0001", Now, approvers).Value;
        _ = leaver.Deactivate(StaffDeactivationReason.Other, "admin-0001", Now.AddMinutes(1), ActiveStaff.Of(["admin-0001", "admin-0002"]));
        var writer = new StaffDirectoryStore(scope.DbContext);
        writer.Add(StaffDirectory.Create());
        foreach (var member in new[] { initial, operatorMember, reader, leaver })
        {
            writer.Add(member);
        }

        await scope.DbContext.SaveEntities(ct);
        var store = new StaffDirectoryStore(await scope.LeaseNextDbContext());

        // Act
        var approverSubjects = await store.GetActiveApproverSubjects(ct);
        var storedOperator = await store.GetById(operatorMember.Id, ct);
        var storedReader = await store.FindBySubject("reader-0001", ct);

        // Assert
        approverSubjects.ShouldBe(["admin-0001"]);
        storedOperator.ShouldNotBeNull().Role.ShouldBe(StaffRole.Operator);
        storedReader.ShouldNotBeNull().Role.ShouldBe(StaffRole.Reader);
    }
}
