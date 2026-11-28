using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.UnitTests.Domain.Staff;

public sealed class StaffMemberTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void The_initial_member_is_active_and_records_a_count_of_one()
    {
        // Arrange
        const string subject = "admin-0001";

        // Act
        var result = StaffMember.RegisterInitial(subject, "Ana Admin", Now);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var member = result.Value;
        member.Id.ShouldBe(StaffMember.InitialMemberId);
        member.SubjectId.ShouldBe(subject);
        member.IsActive.ShouldBeTrue();
        var change = member.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<StaffDirectoryChangedDomainEvent>();
        change.Change.ShouldBe(StaffDirectoryChange.Initialized);
        change.ActiveStaffCount.ShouldBe(1);
        change.ActorId.ShouldBe(subject);
    }

    [Fact]
    public void Registering_a_member_raises_the_count_used_by_later_decisions()
    {
        // Arrange
        var current = ActiveStaff.Of(["admin-0001"]);

        // Act
        var result = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", "admin-0001", Now, current);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var change = result.Value.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<StaffDirectoryChangedDomainEvent>();
        change.Change.ShouldBe(StaffDirectoryChange.Added);
        change.ActiveStaffCount.ShouldBe(2);
        change.ActorId.ShouldBe("admin-0001");
    }

    [Fact]
    public void Registering_an_active_subject_again_is_a_conflict()
    {
        // Arrange
        var current = ActiveStaff.Of(["admin-0001"]);

        // Act
        var result = StaffMember.Register(Guid.CreateVersion7(), "admin-0001", "Ana", "admin-0001", Now, current);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Theory]
    [InlineData("", "Bruno")]
    [InlineData("staff-0002", "")]
    [InlineData("staff-0002", " Bruno")]
    [InlineData("staff\u00010002", "Bruno")]
    public void Registering_rejects_blank_padded_or_control_values(string subject, string displayName)
    {
        // Arrange
        var current = ActiveStaff.Of(["admin-0001"]);

        // Act
        var result = StaffMember.Register(Guid.CreateVersion7(), subject, displayName, "admin-0001", Now, current);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void Deactivating_a_member_lowers_the_count_and_keeps_the_record()
    {
        // Arrange
        var member = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", "admin-0001", Now, ActiveStaff.Of(["admin-0001"])).Value;
        member.ClearDomainEvents();
        var current = ActiveStaff.Of(["admin-0001", "staff-0002"]);

        // Act
        var result = member.Deactivate("admin-0001", Now.AddMinutes(1), current);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        member.IsActive.ShouldBeFalse();
        member.DeactivatedAt.ShouldBe(Now.AddMinutes(1));
        var change = member.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<StaffDirectoryChangedDomainEvent>();
        change.Change.ShouldBe(StaffDirectoryChange.Deactivated);
        change.ActiveStaffCount.ShouldBe(1);
    }

    [Fact]
    public void The_last_active_member_cannot_be_deactivated()
    {
        // Arrange
        var member = StaffMember.RegisterInitial("admin-0001", "Ana", Now).Value;

        // Act
        var result = member.Deactivate("admin-0001", Now.AddMinutes(1), ActiveStaff.Of(["admin-0001"]));

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        member.IsActive.ShouldBeTrue();
    }

    [Fact]
    public void Deactivating_an_inactive_member_is_a_conflict()
    {
        // Arrange
        var member = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", "admin-0001", Now, ActiveStaff.Of(["admin-0001"])).Value;
        _ = member.Deactivate("admin-0001", Now, ActiveStaff.Of(["admin-0001", "staff-0002"]));

        // Act
        var result = member.Deactivate("admin-0001", Now, ActiveStaff.Of(["admin-0001", "staff-0003"]));

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
    }
}
