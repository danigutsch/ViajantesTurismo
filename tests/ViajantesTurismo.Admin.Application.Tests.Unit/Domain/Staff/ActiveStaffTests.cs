using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Staff;

public sealed class ActiveStaffTests
{
    [Fact]
    public void A_single_active_member_does_not_require_a_second_person()
    {
        // Arrange
        var staff = ActiveStaff.Of(["admin-0001"]);

        // Act
        var satisfied = staff.SatisfiesSecondPersonRule("admin-0001", null);

        // Assert
        staff.Count.ShouldBe(1);
        staff.RequiresSecondPerson.ShouldBeFalse();
        satisfied.ShouldBeTrue();
    }

    [Fact]
    public void Two_active_members_require_a_different_active_second_person()
    {
        // Arrange
        var staff = ActiveStaff.Of(["admin-0001", "admin-0002"]);

        // Act
        var missing = staff.SatisfiesSecondPersonRule("admin-0001", null);
        var self = staff.SatisfiesSecondPersonRule("admin-0001", "admin-0001");
        var other = staff.SatisfiesSecondPersonRule("admin-0001", "admin-0002");

        // Assert
        staff.RequiresSecondPerson.ShouldBeTrue();
        missing.ShouldBeFalse();
        self.ShouldBeFalse();
        other.ShouldBeTrue();
    }

    [Fact]
    public void A_deactivated_member_cannot_satisfy_a_second_person_requirement()
    {
        // Arrange
        var staff = ActiveStaff.Of(["admin-0001", "admin-0002"]);

        // Act
        var satisfied = staff.SatisfiesSecondPersonRule("admin-0001", "former-0003");

        // Assert
        staff.Includes("former-0003").ShouldBeFalse();
        satisfied.ShouldBeFalse();
    }

    [Fact]
    public void Duplicate_subjects_count_once()
    {
        // Arrange
        string[] subjects = ["admin-0001", "admin-0001", "admin-0002"];

        // Act
        var staff = ActiveStaff.Of(subjects);

        // Assert
        staff.Count.ShouldBe(2);
    }

    [Fact]
    public void A_missing_subject_is_never_an_active_member()
    {
        // Arrange
        var staff = ActiveStaff.Of(["admin-0001", " ", ""]);

        // Act
        var includesNull = staff.Includes(null);
        var includesBlank = staff.Includes(" ");

        // Assert
        staff.Count.ShouldBe(1);
        includesNull.ShouldBeFalse();
        includesBlank.ShouldBeFalse();
    }

    [Fact]
    public void Snapshots_of_the_same_members_are_equal_in_any_order()
    {
        // Arrange
        var first = ActiveStaff.Of(["admin-0001", "admin-0002"]);
        var reordered = ActiveStaff.Of(["admin-0002", "admin-0001"]);
        var other = ActiveStaff.Of(["admin-0001", "admin-0003"]);

        // Act
        var same = first.Equals(reordered);
        var different = first.Equals(other);

        // Assert
        same.ShouldBeTrue();
        first.GetHashCode().ShouldBe(reordered.GetHashCode());
        different.ShouldBeFalse();
    }

    [Fact]
    public void A_request_made_while_two_members_were_active_keeps_the_requirement_after_one_leaves()
    {
        // Arrange
        var registered = new DateTimeOffset(2026, 11, 1, 9, 0, 0, TimeSpan.Zero);
        var requested = registered.AddDays(1);
        var left = registered.AddDays(2);
        var staff = ActiveStaff.Of(
        [
            new StaffTenure("admin-0001", registered, null),
            new StaffTenure("admin-0002", registered, left),
            new StaffTenure(" ", registered, null),
        ]);

        // Act
        var alone = staff.SatisfiesSecondPersonRule("admin-0001", "admin-0001", requested);
        var former = staff.SatisfiesSecondPersonRule("admin-0001", "admin-0002", requested);
        var afterLeaving = staff.SatisfiesSecondPersonRule("admin-0001", "admin-0001", left);
        var beforeRegistration = staff.SatisfiesSecondPersonRule("admin-0001", "admin-0001", registered.AddDays(-1));

        // Assert
        staff.Count.ShouldBe(1);
        staff.RequiresSecondPerson.ShouldBeFalse();
        staff.RequiredSecondPersonAt(requested).ShouldBeTrue();
        alone.ShouldBeFalse();
        former.ShouldBeFalse();
        afterLeaving.ShouldBeTrue();
        beforeRegistration.ShouldBeTrue();
    }

    [Fact]
    public void A_request_made_by_a_sole_member_needs_a_second_person_once_two_are_active()
    {
        // Arrange
        var registered = new DateTimeOffset(2026, 11, 1, 9, 0, 0, TimeSpan.Zero);
        var requested = registered.AddDays(1);
        var staff = ActiveStaff.Of(
        [
            new StaffTenure("admin-0001", registered, null),
            new StaffTenure("admin-0002", registered.AddDays(2), null),
        ]);

        // Act
        var alone = staff.SatisfiesSecondPersonRule("admin-0001", "admin-0001", requested);
        var other = staff.SatisfiesSecondPersonRule("admin-0001", "admin-0002", requested);

        // Assert
        staff.RequiredSecondPersonAt(requested).ShouldBeFalse();
        alone.ShouldBeFalse();
        other.ShouldBeTrue();
    }

    [Fact]
    public void Snapshots_with_different_tenures_are_not_equal()
    {
        // Arrange
        var registered = new DateTimeOffset(2026, 11, 1, 9, 0, 0, TimeSpan.Zero);
        var first = ActiveStaff.Of([new StaffTenure("admin-0001", registered, null), new StaffTenure("admin-0002", registered, registered.AddDays(1))]);
        var same = ActiveStaff.Of([new StaffTenure("admin-0002", registered, registered.AddDays(1)), new StaffTenure("admin-0001", registered, null)]);
        var other = ActiveStaff.Of([new StaffTenure("admin-0001", registered, null)]);

        // Act
        var equal = first.Equals(same);
        var different = first.Equals(other);

        // Assert
        equal.ShouldBeTrue();
        different.ShouldBeFalse();
    }
}
