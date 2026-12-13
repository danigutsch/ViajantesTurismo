using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Staff;

public sealed class StaffTenureTests
{
    private static readonly DateTimeOffset RegisteredAt = new(2030, 1, 10, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(59, true)]
    [InlineData(60, false)]
    [InlineData(61, false)]
    public void Deactivated_member_is_covered_from_registration_until_just_before_deactivation(int minutesAfterRegistration, bool covered)
    {
        // Arrange
        var tenure = new StaffTenure("admin-0001", RegisteredAt, RegisteredAt.AddMinutes(60));

        // Act
        var covers = tenure.Covers(RegisteredAt.AddMinutes(minutesAfterRegistration));

        // Assert
        covers.ShouldBe(covered);
        tenure.IsActive.ShouldBeFalse();
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(100000, true)]
    public void Active_member_is_covered_from_registration_onwards(int minutesAfterRegistration, bool covered)
    {
        // Arrange
        var tenure = new StaffTenure("admin-0001", RegisteredAt, null);

        // Act
        var covers = tenure.Covers(RegisteredAt.AddMinutes(minutesAfterRegistration));

        // Assert
        covers.ShouldBe(covered);
        tenure.IsActive.ShouldBeTrue();
    }
}
