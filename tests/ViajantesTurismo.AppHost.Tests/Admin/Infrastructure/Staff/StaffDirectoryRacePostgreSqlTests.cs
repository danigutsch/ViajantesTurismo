using SharedKernel.Results;
using SharedKernel.Mediator;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Concurrency;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Staff;

/// <summary>Proves that of two concurrent changes of the staff directory only one commits, so the active count each of them used is true.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class StaffDirectoryRacePostgreSqlTests(AppHostPostgreSqlFixture fixture) : IClassFixture<AppHostPostgreSqlFixture>
{
    private const string Directory = "staff.members";

    [Fact]
    public async Task Two_admins_who_deactivate_each_other_leave_one_active_member()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CommandRaceScenario.Create(fixture, ct);
        await scenario.Prepare(new EnsureInitialStaffMemberCommand("ana", "Ana"), ct);
        var bruno = new RegisterStaffMemberCommand(Guid.CreateVersion7(), "bruno", "Bruno", StaffRole.Admin, true, "ana");
        await scenario.Prepare(bruno, ct);
        var ana = (await scenario.Session.ReadStaff(ct)).Where(member => member.SubjectId == "ana").ShouldHaveSingleItem();

        // Act
        var raced = await scenario.Race(
            [Directory], new DeactivateStaffMemberCommand(bruno.MemberId, "ana", StaffDeactivationReason.Other), new DeactivateStaffMemberCommand(ana.Id, "bruno", StaffDeactivationReason.Other), ct);
        var members = await scenario.Session.ReadStaff(ct);

        // Assert
        raced.Where(error => error is null).ShouldHaveSingleItem();
        raced.Where(error => error is not null).ShouldHaveSingleItem().ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
        members.Where(member => member.IsActive).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Two_first_admins_create_one_initial_member()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CommandRaceScenario.Create(fixture, ct);

        // Act
        var raced = await scenario.Race(
            [Directory], new EnsureInitialStaffMemberCommand("ana", "Ana"), new EnsureInitialStaffMemberCommand("bruno", "Bruno"), ct);
        var repeated = await scenario.Send(new EnsureInitialStaffMemberCommand(raced[0] is null ? "bruno" : "ana", "Repeated"), ct);
        var members = await scenario.Session.ReadStaff(ct);

        // Assert
        raced.Where(error => error is null).ShouldHaveSingleItem();
        raced.Where(error => error is not null).ShouldHaveSingleItem().ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
        repeated.ShouldBeNull();
        members.ShouldHaveSingleItem().SubjectId.ShouldBe(raced[0] is null ? "ana" : "bruno");
    }

    [Fact]
    public async Task One_subject_is_registered_once_under_two_identifiers()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CommandRaceScenario.Create(fixture, ct);
        await scenario.Prepare(new EnsureInitialStaffMemberCommand("ana", "Ana"), ct);

        // Act
        var raced = await scenario.Race(
            [Directory],
            new RegisterStaffMemberCommand(Guid.CreateVersion7(), "bruno", "Bruno", StaffRole.Admin, true, "ana"),
            new RegisterStaffMemberCommand(Guid.CreateVersion7(), "bruno", "Bruno", StaffRole.Admin, true, "ana"),
            ct);
        var members = await scenario.Session.ReadStaff(ct);

        // Assert
        raced.Where(error => error is null).ShouldHaveSingleItem();
        raced.Where(error => error is not null).ShouldHaveSingleItem().ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
        members.Where(member => member.SubjectId == "bruno").ShouldHaveSingleItem();
    }

    [Fact]
    public async Task One_registration_sent_twice_at_once_is_stored_once_and_its_repeat_is_already_created()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CommandRaceScenario.Create(fixture, ct);
        var registration = new RegisterStaffMemberCommand(Guid.CreateVersion7(), "bruno", "Bruno", StaffRole.Admin, true, "ana");

        // Act
        var raced = await scenario.Race([Directory], registration, registration, ct);
        var repeated = await scenario.Send(registration, ct);

        // Assert
        raced.Where(error => error is null).ShouldHaveSingleItem();
        raced.Where(error => error is not null).ShouldHaveSingleItem().ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
        repeated.ShouldBe(CreationResults.AlreadyCreated().ErrorDetails);
    }
}
