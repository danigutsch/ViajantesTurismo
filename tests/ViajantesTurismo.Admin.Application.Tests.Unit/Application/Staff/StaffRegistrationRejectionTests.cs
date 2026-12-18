using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Staff;

public sealed class StaffRegistrationRejectionTests
{
    [Fact]
    public async Task Registering_a_member_without_a_display_name_is_invalid_and_adds_no_member()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;
        _ = await harness.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, "Ana Admin"), ct);
        var savesBefore = harness.UnitOfWork.SaveEntitiesCallCount;

        // Act
        var result = await harness.Register.Handle(new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.SecondStaffId, " ", StaffRole.Admin, true, StaffDirectoryHarness.AdminId), ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        harness.Store.Members.ShouldHaveSingleItem().SubjectId.ShouldBe(StaffDirectoryHarness.AdminId);
        harness.UnitOfWork.SaveEntitiesCallCount.ShouldBe(savesBefore);
    }

    [Fact]
    public async Task Registering_a_subject_that_is_already_an_active_member_is_refused()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;
        _ = await harness.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, "Ana Admin"), ct);

        // Act
        var result = await harness.Register.Handle(new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.AdminId, "Ana Again", StaffRole.Admin, true, StaffDirectoryHarness.AdminId), ct);

        // Assert
        result.ShouldBe(StaffErrors.AlreadyRegistered().ConvertError<Guid>());
        harness.Store.Members.ShouldHaveSingleItem().DisplayName.ShouldBe("Ana Admin");
    }

    [Theory]
    [InlineData(StaffRole.None)]
    [InlineData((StaffRole)42)]
    public async Task Registering_a_member_without_a_defined_role_is_invalid_and_adds_no_member(StaffRole role)
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;
        _ = await harness.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, "Ana Admin"), ct);

        // Act
        var result = await harness.Register.Handle(new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.SecondStaffId, "Bruno", role, true, StaffDirectoryHarness.AdminId), ct);

        // Assert
        result.ShouldBe(StaffErrors.Invalid("role").ConvertError<Guid>());
        harness.Store.Members.ShouldHaveSingleItem().SubjectId.ShouldBe(StaffDirectoryHarness.AdminId);
    }

    [Fact]
    public async Task Registering_the_subject_of_an_operator_again_is_refused_although_operators_are_not_approvers()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;
        _ = await harness.Register.Handle(new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.SecondStaffId, "Bruno", StaffRole.Operator, true, StaffDirectoryHarness.AdminId), ct);

        // Act
        var result = await harness.Register.Handle(new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.SecondStaffId, "Bruno", StaffRole.Admin, true, StaffDirectoryHarness.AdminId), ct);

        // Assert
        result.ShouldBe(StaffErrors.AlreadyRegistered().ConvertError<Guid>());
        harness.Store.Members.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Repeating_a_registration_is_an_already_created_conflict_before_the_subject_check()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;
        _ = await harness.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, "Ana Admin"), ct);
        var command = new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.SecondStaffId, "Bruno", StaffRole.Admin, true, StaffDirectoryHarness.AdminId);
        var first = await harness.Register.Handle(command, ct);

        // Act
        var repeated = await harness.Register.Handle(command, ct);

        // Assert
        first.Value.ShouldBe(command.MemberId);
        repeated.ErrorDetails.ShouldBe(CreationResults.AlreadyCreated().ErrorDetails);
        harness.Store.Members.Count.ShouldBe(2);
    }
}
