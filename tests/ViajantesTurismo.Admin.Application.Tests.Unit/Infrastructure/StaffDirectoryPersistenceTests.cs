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
        var second = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno Private", "admin-0001", Now, ActiveStaff.Of(["admin-0001"])).Value;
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
    public async Task Staging_directory_audit_evidence_outside_a_save_is_refused()
    {
        // Arrange
        var record = new StaffDirectoryAuditRecord(Guid.CreateVersion7(), Guid.CreateVersion7(), StaffDirectoryChange.Initialized, "admin-0001", 1, Now.UtcDateTime);
        Func<Task> append = async () => await new StaffDirectoryAuditTrailSink().Append(record, CancellationToken.None);

        // Act
        var exception = await append.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldContain("current AdminWriteDbContext SaveChanges", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_saved_member_is_found_by_ID_and_by_subject_including_after_deactivation()
    {
        // Arrange
        await using var scope = AdminWriteDbContextTestFactory.CreateWithGeneratedIntegrationEventDispatcher();
        var ct = TestContext.Current.CancellationToken;
        var initial = StaffMember.RegisterInitial("admin-0001", "Ana", Now).Value;
        var second = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", "admin-0001", Now, ActiveStaff.Of(["admin-0001"])).Value;
        _ = second.Deactivate("admin-0001", Now.AddMinutes(1), ActiveStaff.Of(["admin-0001", "staff-0002"]));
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
        var tenures = await store.GetTenures(ct);

        // Assert
        byId.ShouldNotBeNull().IsActive.ShouldBeFalse();
        bySubject.ShouldNotBeNull().Id.ShouldBe(second.Id);
        unknown.ShouldBeNull();
        tenures.Where(tenure => tenure.IsActive).Select(tenure => tenure.SubjectId).ShouldBe(["admin-0001"]);
        tenures.Where(tenure => !tenure.IsActive).ShouldHaveSingleItem().ShouldBe(new StaffTenure("staff-0002", Now, Now.AddMinutes(1)));
    }
}
