using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Staff;

public sealed class StaffRoleChangeTests
{
    [Fact]
    public async Task Promoting_an_operator_with_the_provider_confirmation_adds_an_approver_and_audits_the_new_count()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;
        _ = await harness.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, "Ana"), ct);
        var memberId = (await harness.Register.Handle(
            new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.SecondStaffId, "Bruno", StaffRole.Operator, false, StaffDirectoryHarness.AdminId), ct)).Value;

        // Act
        var result = await harness.ChangeRole.Handle(new ChangeStaffMemberRoleCommand(memberId, StaffRole.Admin, true, StaffDirectoryHarness.AdminId), ct);
        var staff = await harness.Reader.ForDecision(StaffDirectoryHarness.AdminId, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        staff.Count.ShouldBe(2);
        staff.RequiresSecondPerson.ShouldBeTrue();
        var change = harness.Store.Members.Where(member => member.Id == memberId).ShouldHaveSingleItem().GetDomainEvents().OfType<StaffDirectoryChangedDomainEvent>().Last();
        change.Change.ShouldBe(StaffDirectoryChange.RoleChanged);
        change.ActiveStaffCount.ShouldBe(2);
        change.ActorId.ShouldBe(StaffDirectoryHarness.AdminId);
    }

    [Fact]
    public async Task Promoting_to_admin_without_the_provider_confirmation_is_invalid_and_changes_nothing()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;
        _ = await harness.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, "Ana"), ct);
        var memberId = (await harness.Register.Handle(
            new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.SecondStaffId, "Bruno", StaffRole.Operator, false, StaffDirectoryHarness.AdminId), ct)).Value;
        var savesBefore = harness.UnitOfWork.SaveEntitiesCallCount;

        // Act
        var result = await harness.ChangeRole.Handle(new ChangeStaffMemberRoleCommand(memberId, StaffRole.Admin, false, StaffDirectoryHarness.AdminId), ct);

        // Assert
        result.ShouldBe(StaffErrors.RoleNotConfirmed());
        harness.Store.Members.Where(member => member.Id == memberId).ShouldHaveSingleItem().Role.ShouldBe(StaffRole.Operator);
        harness.UnitOfWork.SaveEntitiesCallCount.ShouldBe(savesBefore);
    }

    [Fact]
    public async Task Registering_an_admin_without_the_provider_confirmation_is_invalid_and_adds_no_member()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;
        _ = await harness.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, "Ana"), ct);

        // Act
        var result = await harness.Register.Handle(
            new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.SecondStaffId, "Bruno", StaffRole.Admin, false, StaffDirectoryHarness.AdminId), ct);

        // Assert
        result.ShouldBe(StaffErrors.RoleNotConfirmed().ConvertError<Guid>());
        harness.Store.Members.ShouldHaveSingleItem().SubjectId.ShouldBe(StaffDirectoryHarness.AdminId);
    }

    [Fact]
    public async Task Demoting_the_last_active_admin_is_refused_while_an_operator_is_listed()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;
        _ = await harness.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, "Ana"), ct);
        var adminId = harness.Store.Members.ShouldHaveSingleItem().Id;
        _ = await harness.Register.Handle(
            new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.SecondStaffId, "Bruno", StaffRole.Operator, false, StaffDirectoryHarness.AdminId), ct);

        // Act
        var result = await harness.ChangeRole.Handle(new ChangeStaffMemberRoleCommand(adminId, StaffRole.Operator, false, StaffDirectoryHarness.AdminId), ct);

        // Assert
        result.ShouldBe(StaffErrors.LastActiveAdmin());
        harness.Store.Members.Where(member => member.Id == adminId).ShouldHaveSingleItem().Role.ShouldBe(StaffRole.Admin);
    }

    [Fact]
    public async Task Demoting_one_of_two_admins_leaves_the_other_to_decide_alone()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;
        _ = await harness.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, "Ana"), ct);
        var secondId = (await harness.Register.Handle(
            new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.SecondStaffId, "Bruno", StaffRole.Admin, true, StaffDirectoryHarness.AdminId), ct)).Value;

        // Act
        var result = await harness.ChangeRole.Handle(new ChangeStaffMemberRoleCommand(secondId, StaffRole.Reader, false, StaffDirectoryHarness.AdminId), ct);
        var staff = await harness.Reader.ForDecision(StaffDirectoryHarness.AdminId, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        staff.Count.ShouldBe(1);
        staff.Includes(StaffDirectoryHarness.SecondStaffId).ShouldBeFalse();
        harness.Store.Members.Where(member => member.Id == secondId).ShouldHaveSingleItem().GetDomainEvents().OfType<StaffDirectoryChangedDomainEvent>().Last().ActiveStaffCount.ShouldBe(1);
    }

    [Fact]
    public async Task Changing_to_the_role_the_member_already_holds_is_a_conflict()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;
        _ = await harness.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, "Ana"), ct);
        var memberId = (await harness.Register.Handle(
            new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.SecondStaffId, "Bruno", StaffRole.Operator, false, StaffDirectoryHarness.AdminId), ct)).Value;

        // Act
        var result = await harness.ChangeRole.Handle(new ChangeStaffMemberRoleCommand(memberId, StaffRole.Operator, false, StaffDirectoryHarness.AdminId), ct);

        // Assert
        result.ShouldBe(StaffErrors.RoleUnchanged());
    }

    [Fact]
    public async Task An_inactive_member_cannot_change_role()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;
        _ = await harness.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, "Ana"), ct);
        var memberId = (await harness.Register.Handle(
            new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.SecondStaffId, "Bruno", StaffRole.Operator, false, StaffDirectoryHarness.AdminId), ct)).Value;
        _ = await harness.Deactivate.Handle(new DeactivateStaffMemberCommand(memberId, StaffDirectoryHarness.AdminId, StaffDeactivationReason.Other), ct);

        // Act
        var result = await harness.ChangeRole.Handle(new ChangeStaffMemberRoleCommand(memberId, StaffRole.Reader, false, StaffDirectoryHarness.AdminId), ct);

        // Assert
        result.ShouldBe(StaffErrors.MemberInactive());
    }

    [Fact]
    public async Task An_unknown_member_is_not_found()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;
        _ = await harness.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, "Ana"), ct);

        // Act
        var result = await harness.ChangeRole.Handle(new ChangeStaffMemberRoleCommand(Guid.CreateVersion7(), StaffRole.Reader, false, StaffDirectoryHarness.AdminId), ct);

        // Assert
        result.ShouldBe(StaffErrors.MemberNotFound());
    }

    [Theory]
    [InlineData(StaffRole.None)]
    [InlineData((StaffRole)42)]
    public async Task A_role_that_a_member_cannot_hold_is_invalid(StaffRole role)
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;
        _ = await harness.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, "Ana"), ct);
        var memberId = (await harness.Register.Handle(
            new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.SecondStaffId, "Bruno", StaffRole.Operator, false, StaffDirectoryHarness.AdminId), ct)).Value;

        // Act
        var result = await harness.ChangeRole.Handle(new ChangeStaffMemberRoleCommand(memberId, role, false, StaffDirectoryHarness.AdminId), ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task A_change_with_a_blank_actor_is_invalid()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;
        _ = await harness.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, "Ana"), ct);
        var memberId = (await harness.Register.Handle(
            new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.SecondStaffId, "Bruno", StaffRole.Operator, false, StaffDirectoryHarness.AdminId), ct)).Value;
        var member = harness.Store.Members.Where(candidate => candidate.Id == memberId).ShouldHaveSingleItem();

        // Act
        var result = member.ChangeRole(StaffRole.Reader, " ", harness.Clock.GetUtcNow(), ActiveStaff.Of([StaffDirectoryHarness.AdminId]));

        // Assert
        result.ShouldBe(StaffErrors.Invalid("actor"));
    }
}
