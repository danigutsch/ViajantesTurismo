using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.UnitTests.Domain.Staff;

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
}
