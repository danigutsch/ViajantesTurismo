using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Staff;

public sealed class StaffDirectoryPayloadRedactionTests
{
    [Fact]
    public void Staff_directory_payloads_never_print_the_subject_or_display_name()
    {
        // Arrange
        var created = new CreateStaffMemberDto { Id = Guid.CreateVersion7(), SubjectId = "staff-0002", DisplayName = "Bruno Private", Role = StaffRoleDto.Admin };
        var read = new GetStaffMemberDto
        {
            Id = Guid.CreateVersion7(),
            SubjectId = "staff-0002",
            DisplayName = "Bruno Private",
            Role = StaffRoleDto.Admin,
            IsActive = true,
            RegisteredAt = new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.Zero),
        };

        // Act
        string[] printed = [created.ToString(), read.ToString()];

        // Assert
        printed.ShouldBe(["CreateStaffMemberDto [redacted]", "GetStaffMemberDto [redacted]"]);
    }
}
