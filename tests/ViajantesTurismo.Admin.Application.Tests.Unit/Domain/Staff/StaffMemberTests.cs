using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Staff;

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
        member.Id.ShouldNotBe(Guid.Empty);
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
        var result = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", StaffRole.Admin, "admin-0001", Now, current);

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
        var result = StaffMember.Register(Guid.CreateVersion7(), "admin-0001", "Ana", StaffRole.Admin, "admin-0001", Now, current);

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
        var result = StaffMember.Register(Guid.CreateVersion7(), subject, displayName, StaffRole.Admin, "admin-0001", Now, current);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void Deactivating_a_member_lowers_the_count_and_keeps_the_record()
    {
        // Arrange
        var member = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", StaffRole.Admin, "admin-0001", Now, ActiveStaff.Of(["admin-0001"])).Value;
        member.ClearDomainEvents();
        var current = ActiveStaff.Of(["admin-0001", "staff-0002"]);

        // Act
        var result = member.Deactivate(StaffDeactivationReason.LeftTheCompany, "admin-0001", Now.AddMinutes(1), current);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        member.IsActive.ShouldBeFalse();
        member.DeactivatedAt.ShouldBe(Now.AddMinutes(1));
        var change = member.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<StaffDirectoryChangedDomainEvent>();
        change.Change.ShouldBe(StaffDirectoryChange.Deactivated);
        change.ActiveStaffCount.ShouldBe(1);
        change.DeactivationReason.ShouldBe(StaffDeactivationReason.LeftTheCompany);
    }

    [Theory]
    [InlineData(StaffDeactivationReason.None)]
    [InlineData((StaffDeactivationReason)99)]
    public void Deactivating_without_a_named_reason_is_refused_and_changes_nothing(StaffDeactivationReason reason)
    {
        // Arrange
        var member = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", StaffRole.Operator, "admin-0001", Now, ActiveStaff.Of(["admin-0001"])).Value;
        member.ClearDomainEvents();

        // Act
        var result = member.Deactivate(reason, "admin-0001", Now.AddMinutes(1), ActiveStaff.Of(["admin-0001"]));

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        member.IsActive.ShouldBeTrue();
        member.GetDomainEvents().ShouldBeEmpty();
    }

    [Fact]
    public void The_last_active_member_cannot_be_deactivated()
    {
        // Arrange
        var member = StaffMember.RegisterInitial("admin-0001", "Ana", Now).Value;

        // Act
        var result = member.Deactivate(StaffDeactivationReason.Other, "admin-0001", Now.AddMinutes(1), ActiveStaff.Of(["admin-0001"]));

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        member.IsActive.ShouldBeTrue();
    }

    [Fact]
    public void Deactivating_an_inactive_member_is_a_conflict()
    {
        // Arrange
        var member = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", StaffRole.Admin, "admin-0001", Now, ActiveStaff.Of(["admin-0001"])).Value;
        _ = member.Deactivate(StaffDeactivationReason.Other, "admin-0001", Now, ActiveStaff.Of(["admin-0001", "staff-0002"]));

        // Act
        var result = member.Deactivate(StaffDeactivationReason.Other, "admin-0001", Now, ActiveStaff.Of(["admin-0001", "staff-0003"]));

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" admin-0001")]
    [InlineData("admin\u00010001")]
    public void The_initial_member_rejects_a_blank_padded_or_control_subject(string subject)
    {
        // Arrange
        var at = Now;

        // Act
        var result = StaffMember.RegisterInitial(subject, "Ana Admin", at);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void Registering_rejects_an_empty_ID()
    {
        // Arrange
        var current = ActiveStaff.Of(["admin-0001"]);

        // Act
        var empty = StaffMember.Register(Guid.Empty, "staff-0002", "Bruno", StaffRole.Admin, "admin-0001", Now, current);

        // Assert
        empty.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void Registering_rejects_a_display_name_that_is_too_long_or_holds_a_control_character()
    {
        // Arrange
        var current = ActiveStaff.Of(["admin-0001"]);
        var longest = new string('B', StaffDirectoryLimits.MaxDisplayNameLength);

        // Act
        var accepted = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", longest, StaffRole.Admin, "admin-0001", Now, current);
        var tooLong = StaffMember.Register(Guid.CreateVersion7(), "staff-0003", longest + "B", StaffRole.Admin, "admin-0001", Now, current);
        var control = StaffMember.Register(Guid.CreateVersion7(), "staff-0004", "Bru\u0007no", StaffRole.Admin, "admin-0001", Now, current);

        // Assert
        accepted.IsSuccess.ShouldBeTrue();
        tooLong.Status.ShouldBe(ResultStatus.Invalid);
        control.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void Registering_requires_a_valid_actor_and_a_UTC_instant()
    {
        // Arrange
        var current = ActiveStaff.Of(["admin-0001"]);
        var local = new DateTimeOffset(2026, 11, 28, 7, 0, 0, TimeSpan.FromHours(-3));

        // Act
        var blankActor = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", StaffRole.Admin, " ", Now, current);
        var tooLongActor = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", StaffRole.Admin, new string('a', StaffDirectoryLimits.MaxSubjectIdLength + 1), Now, current);
        var unset = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", StaffRole.Admin, "admin-0001", default, current);
        var offset = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", StaffRole.Admin, "admin-0001", local, current);

        // Assert
        blankActor.Status.ShouldBe(ResultStatus.Invalid);
        tooLongActor.Status.ShouldBe(ResultStatus.Invalid);
        unset.Status.ShouldBe(ResultStatus.Invalid);
        offset.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void Deactivating_requires_a_valid_actor_and_a_UTC_instant_and_keeps_the_member_active_otherwise()
    {
        // Arrange
        var member = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", StaffRole.Admin, "admin-0001", Now, ActiveStaff.Of(["admin-0001"])).Value;
        member.ClearDomainEvents();
        var current = ActiveStaff.Of(["admin-0001", "staff-0002"]);

        // Act
        var blankActor = member.Deactivate(StaffDeactivationReason.Other, "", Now.AddMinutes(1), current);
        var local = member.Deactivate(StaffDeactivationReason.Other, "admin-0001", Now.AddMinutes(1).ToOffset(TimeSpan.FromHours(2)), current);

        // Assert
        blankActor.Status.ShouldBe(ResultStatus.Invalid);
        local.Status.ShouldBe(ResultStatus.Invalid);
        member.IsActive.ShouldBeTrue();
        member.DeactivatedAt.ShouldBeNull();
        member.GetDomainEvents().ShouldBeEmpty();
    }

    [Fact]
    public void Deactivating_a_member_missing_from_the_snapshot_records_the_snapshot_count_unchanged()
    {
        // Arrange
        var member = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", StaffRole.Admin, "admin-0001", Now, ActiveStaff.Of(["admin-0001"])).Value;
        member.ClearDomainEvents();
        var current = ActiveStaff.Of(["admin-0001", "staff-0003"]);

        // Act
        var result = member.Deactivate(StaffDeactivationReason.Other, "admin-0001", Now.AddMinutes(1), current);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var change = member.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<StaffDirectoryChangedDomainEvent>();
        change.ActiveStaffCount.ShouldBe(2);
    }

    [Fact]
    public void The_initial_member_is_an_admin()
    {
        // Arrange
        const string subject = "admin-0001";

        // Act
        var member = StaffMember.RegisterInitial(subject, "Ana Admin", Now).Value;

        // Assert
        member.Role.ShouldBe(StaffRole.Admin);
    }

    [Theory]
    [InlineData(StaffRole.Admin, 2)]
    [InlineData(StaffRole.Operator, 1)]
    [InlineData(StaffRole.Reader, 1)]
    public void Registering_a_member_records_the_role_and_counts_only_an_admin_as_an_approver(StaffRole role, int expectedApprovers)
    {
        // Arrange
        var current = ActiveStaff.Of(["admin-0001"]);

        // Act
        var result = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", role, "admin-0001", Now, current);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Role.ShouldBe(role);
        var change = result.Value.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<StaffDirectoryChangedDomainEvent>();
        change.ActiveStaffCount.ShouldBe(expectedApprovers);
    }

    [Theory]
    [InlineData(StaffRole.None)]
    [InlineData((StaffRole)99)]
    public void Registering_a_member_without_a_defined_role_is_invalid(StaffRole role)
    {
        // Arrange
        var current = ActiveStaff.Of(["admin-0001"]);

        // Act
        var result = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", role, "admin-0001", Now, current);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ShouldBe(StaffErrors.Invalid("role").ConvertError<StaffMember>());
    }

    [Fact]
    public void The_last_active_admin_cannot_be_deactivated()
    {
        // Arrange
        var admin = StaffMember.RegisterInitial("admin-0001", "Ana", Now).Value;
        var current = ActiveStaff.Of(["admin-0001"]);
        admin.ClearDomainEvents();

        // Act
        var result = admin.Deactivate(StaffDeactivationReason.Other, "admin-0001", Now.AddMinutes(1), current);

        // Assert
        result.ShouldBe(StaffErrors.LastActiveAdmin());
        admin.IsActive.ShouldBeTrue();
        admin.GetDomainEvents().ShouldBeEmpty();
    }

    [Fact]
    public void An_admin_can_be_deactivated_while_another_admin_stays_active_and_the_count_drops()
    {
        // Arrange
        var admin = StaffMember.Register(Guid.CreateVersion7(), "admin-0002", "Bruno", StaffRole.Admin, "admin-0001", Now, ActiveStaff.Of(["admin-0001"])).Value;
        admin.ClearDomainEvents();
        var current = ActiveStaff.Of(["admin-0001", "admin-0002"]);

        // Act
        var result = admin.Deactivate(StaffDeactivationReason.Other, "admin-0001", Now.AddMinutes(1), current);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        admin.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<StaffDirectoryChangedDomainEvent>().ActiveStaffCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(StaffRole.Operator)]
    [InlineData(StaffRole.Reader)]
    public void A_non_admin_can_always_be_deactivated_and_the_approver_count_does_not_change(StaffRole role)
    {
        // Arrange
        var member = StaffMember.Register(Guid.CreateVersion7(), "staff-0002", "Bruno", role, "admin-0001", Now, ActiveStaff.Of(["admin-0001"])).Value;
        member.ClearDomainEvents();
        var soleAdmin = ActiveStaff.Of(["admin-0001"]);

        // Act
        var result = member.Deactivate(StaffDeactivationReason.Other, "admin-0001", Now.AddMinutes(1), soleAdmin);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        member.IsActive.ShouldBeFalse();
        member.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<StaffDirectoryChangedDomainEvent>().ActiveStaffCount.ShouldBe(1);
    }
}
