using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Staff;

public sealed class StaffDirectoryCommandHandlerTests
{
    [Fact]
    public async Task A_fresh_single_admin_installation_reports_one_active_staff_member()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;

        // Act
        var ensured = await harness.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, "Ana Admin"), ct);
        var again = await harness.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, "Ana Admin"), ct);
        var staff = await harness.Reader.ForDecision(StaffDirectoryHarness.AdminId, ct);

        // Assert
        ensured.IsSuccess.ShouldBeTrue();
        again.IsSuccess.ShouldBeTrue();
        harness.Store.Members.ShouldHaveSingleItem().DisplayName.ShouldBe("Ana Admin");
        staff.Count.ShouldBe(1);
        staff.RequiresSecondPerson.ShouldBeFalse();
    }

    [Fact]
    public async Task First_use_by_a_decision_creates_the_initial_entry()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();

        // Act
        var staff = await harness.Reader.ForDecision(StaffDirectoryHarness.AdminId, TestContext.Current.CancellationToken);

        // Assert
        staff.Count.ShouldBe(1);
        var member = harness.Store.Members.ShouldHaveSingleItem();
        member.SubjectId.ShouldBe(StaffDirectoryHarness.AdminId);
        member.DisplayName.ShouldBe(StaffingReader.InitialDisplayName);
    }

    [Fact]
    public async Task Adding_and_deactivating_members_changes_the_count_used_by_later_decisions()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;

        // Act
        var added = await harness.Register.Handle(
            new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.SecondStaffId, "Bruno", StaffRole.Admin, true, StaffDirectoryHarness.AdminId), ct);
        var afterAdd = await harness.Reader.ForDecision(StaffDirectoryHarness.AdminId, ct);
        var deactivated = await harness.Deactivate.Handle(new DeactivateStaffMemberCommand(added.Value, StaffDirectoryHarness.AdminId, StaffDeactivationReason.Other), ct);
        var afterDeactivation = await harness.Reader.ForDecision(StaffDirectoryHarness.AdminId, ct);

        // Assert
        added.IsSuccess.ShouldBeTrue();
        deactivated.IsSuccess.ShouldBeTrue();
        afterAdd.Count.ShouldBe(2);
        afterAdd.RequiresSecondPerson.ShouldBeTrue();
        afterDeactivation.Count.ShouldBe(1);
        afterDeactivation.SatisfiesSecondPersonRule(StaffDirectoryHarness.AdminId, StaffDirectoryHarness.SecondStaffId).ShouldBeTrue();
        afterDeactivation.Includes(StaffDirectoryHarness.SecondStaffId).ShouldBeFalse();
        harness.UnitOfWork.SaveEntitiesCallCount.ShouldBe(2);
    }

    [Fact]
    public async Task Every_directory_change_is_audited_without_names_or_subjects()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;
        var added = await harness.Register.Handle(
            new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.SecondStaffId, "Bruno Private", StaffRole.Admin, true, StaffDirectoryHarness.AdminId), ct);
        _ = await harness.Deactivate.Handle(new DeactivateStaffMemberCommand(added.Value, StaffDirectoryHarness.AdminId, StaffDeactivationReason.Other), ct);
        var changes = harness.Store.Members.SelectMany(member => member.GetDomainEvents()).OfType<StaffDirectoryChangedDomainEvent>().ToArray();

        // Act
        var records = changes.Select(change => StaffDirectoryAuditTrailMappings.Map(change, harness.Clock.GetUtcNow())).ToArray();

        // Assert
        records.Select(record => record.Change).ShouldBe([StaffDirectoryChange.Initialized, StaffDirectoryChange.Added, StaffDirectoryChange.Deactivated]);
        records.Select(record => record.ActiveStaffCount).ShouldBe([1, 2, 1]);
        records.ShouldAllSatisfy(record => record.ToString().ShouldNotContain("Bruno", StringComparison.Ordinal));
        records.ShouldAllSatisfy(record => record.ToString().ShouldNotContain(StaffDirectoryHarness.SecondStaffId, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Registering_a_known_subject_again_is_a_conflict_even_after_deactivation()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;
        var added = await harness.Register.Handle(
            new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.SecondStaffId, "Bruno", StaffRole.Admin, true, StaffDirectoryHarness.AdminId), ct);
        _ = await harness.Deactivate.Handle(new DeactivateStaffMemberCommand(added.Value, StaffDirectoryHarness.AdminId, StaffDeactivationReason.Other), ct);

        // Act
        var again = await harness.Register.Handle(
            new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.SecondStaffId, "Bruno", StaffRole.Admin, true, StaffDirectoryHarness.AdminId), ct);

        // Assert
        again.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task Deactivating_an_unknown_member_is_not_found_and_the_sole_member_stays_active()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;
        _ = await harness.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, "Ana"), ct);
        var initialId = harness.Store.Members.ShouldHaveSingleItem().Id;

        // Act
        var unknown = await harness.Deactivate.Handle(new DeactivateStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.AdminId, StaffDeactivationReason.Other), ct);
        var sole = await harness.Deactivate.Handle(new DeactivateStaffMemberCommand(initialId, StaffDirectoryHarness.AdminId, StaffDeactivationReason.Other), ct);

        // Assert
        unknown.Status.ShouldBe(ResultStatus.NotFound);
        sole.Status.ShouldBe(ResultStatus.Conflict);
        (await harness.Reader.ForDecision(StaffDirectoryHarness.AdminId, ct)).Count.ShouldBe(1);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("Ana\u0000Admin")]
    public async Task The_initial_member_falls_back_to_the_default_name_when_the_identity_name_is_unusable(string? displayName)
    {
        // Arrange
        var harness = new StaffDirectoryHarness();

        // Act
        var ensured = await harness.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, displayName!), TestContext.Current.CancellationToken);

        // Assert
        ensured.IsSuccess.ShouldBeTrue();
        harness.Store.Members.ShouldHaveSingleItem().DisplayName.ShouldBe(StaffingReader.InitialDisplayName);
        harness.UnitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task The_initial_member_trims_the_identity_name_and_rejects_an_oversized_one()
    {
        // Arrange
        var trimmed = new StaffDirectoryHarness();
        var oversized = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;

        // Act
        _ = await trimmed.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, "  Ana Admin  "), ct);
        _ = await oversized.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, new string('A', StaffDirectoryLimits.MaxDisplayNameLength + 1)), ct);

        // Assert
        trimmed.Store.Members.ShouldHaveSingleItem().DisplayName.ShouldBe("Ana Admin");
        oversized.Store.Members.ShouldHaveSingleItem().DisplayName.ShouldBe(StaffingReader.InitialDisplayName);
    }

    [Fact]
    public async Task A_subject_that_cannot_form_a_directory_entry_fails_the_decision_instead_of_counting_nobody()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        Func<Task> read = () => harness.Reader.ForDecision(" padded-subject", TestContext.Current.CancellationToken);

        // Act
        var exception = await read.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldContain("initial staff member", StringComparison.Ordinal);
        harness.Store.Members.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(StaffRole.Operator)]
    [InlineData(StaffRole.Reader)]
    public async Task Registering_an_operator_or_reader_leaves_the_sole_admin_without_a_second_person_requirement(StaffRole role)
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;

        // Act
        var added = await harness.Register.Handle(
            new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.SecondStaffId, "Bruno", role, true, StaffDirectoryHarness.AdminId), ct);
        var staff = await harness.Reader.ForDecision(StaffDirectoryHarness.AdminId, ct);

        // Assert
        added.IsSuccess.ShouldBeTrue();
        harness.Store.Members.Count(member => member.IsActive).ShouldBe(2);
        staff.Count.ShouldBe(1);
        staff.RequiresSecondPerson.ShouldBeFalse();
        staff.Includes(StaffDirectoryHarness.SecondStaffId).ShouldBeFalse();
        staff.SatisfiesSecondPersonRule(StaffDirectoryHarness.AdminId, null).ShouldBeTrue();
    }

    [Fact]
    public async Task The_last_admin_cannot_be_deactivated_while_an_operator_is_active_and_the_operator_can_be()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;
        _ = await harness.EnsureInitial.Handle(new EnsureInitialStaffMemberCommand(StaffDirectoryHarness.AdminId, "Ana"), ct);
        var adminId = harness.Store.Members.ShouldHaveSingleItem().Id;
        var operatorId = (await harness.Register.Handle(
            new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.SecondStaffId, "Bruno", StaffRole.Operator, true, StaffDirectoryHarness.AdminId), ct)).Value;

        // Act
        var admin = await harness.Deactivate.Handle(new DeactivateStaffMemberCommand(adminId, StaffDirectoryHarness.AdminId, StaffDeactivationReason.Other), ct);
        var operatorResult = await harness.Deactivate.Handle(new DeactivateStaffMemberCommand(operatorId, StaffDirectoryHarness.AdminId, StaffDeactivationReason.Other), ct);

        // Assert
        admin.ShouldBe(StaffErrors.LastActiveAdmin());
        operatorResult.IsSuccess.ShouldBeTrue();
        (await harness.Reader.ForDecision(StaffDirectoryHarness.AdminId, ct)).Count.ShouldBe(1);
    }

    [Fact]
    public async Task With_two_admins_and_an_operator_the_audit_counts_only_the_admins()
    {
        // Arrange
        var harness = new StaffDirectoryHarness();
        var ct = TestContext.Current.CancellationToken;
        _ = await harness.Register.Handle(
            new RegisterStaffMemberCommand(Guid.CreateVersion7(), "operator-0001", "Olga", StaffRole.Operator, true, StaffDirectoryHarness.AdminId), ct);
        _ = await harness.Register.Handle(
            new RegisterStaffMemberCommand(Guid.CreateVersion7(), StaffDirectoryHarness.SecondStaffId, "Bruno", StaffRole.Admin, true, StaffDirectoryHarness.AdminId), ct);

        // Act
        var counts = harness.Store.Members.SelectMany(member => member.GetDomainEvents()).OfType<StaffDirectoryChangedDomainEvent>().Select(change => change.ActiveStaffCount).ToArray();
        var staff = await harness.Reader.ForDecision(StaffDirectoryHarness.AdminId, ct);

        // Assert
        counts.ShouldBe([1, 1, 2]);
        staff.RequiresSecondPerson.ShouldBeTrue();
        staff.SatisfiesSecondPersonRule(StaffDirectoryHarness.AdminId, "operator-0001").ShouldBeFalse();
    }
}
