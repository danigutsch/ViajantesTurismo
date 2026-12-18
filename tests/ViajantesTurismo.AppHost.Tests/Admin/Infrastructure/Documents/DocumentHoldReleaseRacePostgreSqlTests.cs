using SharedKernel.Results;
using SharedKernel.Mediator;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Concurrency;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>Proves that of two concurrent decisions on the release of one hold only one commits.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, ViajantesTurismo.Admin.Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class DocumentHoldReleaseRacePostgreSqlTests(AppHostPostgreSqlFixture fixture) : IClassFixture<AppHostPostgreSqlFixture>
{
    private const string ReleaseRequests = "disposition_hold.release_requests";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_release_is_not_both_approved_and_withdrawn(bool approvalFirst)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CommandRaceScenario.Create(fixture, ct);
        await scenario.Prepare(new EnsureInitialStaffMemberCommand("ana", "Ana"), ct);
        await scenario.Prepare(new RegisterStaffMemberCommand(Guid.CreateVersion7(), "bruno", "Bruno", StaffRole.Admin, true, "ana"), ct);
        var (documentId, holdId) = await scenario.PlaceHold(ct);
        await scenario.Prepare(
            new ReleaseDocumentHoldCommand(documentId, holdId, Guid.CreateVersion7(), "reason.closed", CommandRaceScenario.Actor("ana")), ct);

        var approve = new ApproveDocumentHoldReleaseCommand(documentId, holdId, CommandRaceScenario.Actor("bruno"));
        var withdraw = new WithdrawDocumentHoldReleaseCommand(documentId, holdId, CommandRaceScenario.Actor("ana"));

        // Act
        var raced = approvalFirst
            ? await scenario.Race([ReleaseRequests], approve, withdraw, ct)
            : await scenario.Race([ReleaseRequests], withdraw, approve, ct);
        var (released, requests, operations) = await scenario.ReadHoldRelease(documentId, holdId, ct);

        // Assert
        raced.Where(error => error is null).ShouldHaveSingleItem();
        raced.Where(error => error is not null).ShouldHaveSingleItem().ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
        var approved = raced[0] is null == approvalFirst;
        released.ShouldBe(approved);
        requests.ShouldBe(approved ? 1 : 0);
        operations.ShouldBe(
        [
            DocumentAuditOperation.PlaceHold,
            DocumentAuditOperation.ProposeHoldRelease,
            approved ? DocumentAuditOperation.ReleaseHold : DocumentAuditOperation.WithdrawHoldRelease,
        ]);
    }

    [Fact]
    public async Task A_sole_admin_releases_a_hold_once_under_two_request_identifiers()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CommandRaceScenario.Create(fixture, ct);
        await scenario.Prepare(new EnsureInitialStaffMemberCommand("ana", "Ana"), ct);
        var (documentId, holdId) = await scenario.PlaceHold(ct);

        // Act
        var raced = await scenario.Race(
            [ReleaseRequests],
            new ReleaseDocumentHoldCommand(documentId, holdId, Guid.CreateVersion7(), "reason.first", CommandRaceScenario.Actor("ana")),
            new ReleaseDocumentHoldCommand(documentId, holdId, Guid.CreateVersion7(), "reason.second", CommandRaceScenario.Actor("ana")),
            ct);
        var (released, requests, operations) = await scenario.ReadHoldRelease(documentId, holdId, ct);

        // Assert
        raced.Where(error => error is null).ShouldHaveSingleItem();
        raced.Where(error => error is not null).ShouldHaveSingleItem().ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
        released.ShouldBeTrue();
        requests.ShouldBe(1);
        operations.ShouldBe([DocumentAuditOperation.PlaceHold, DocumentAuditOperation.ReleaseHold]);
    }

    [Fact]
    public async Task Two_members_who_request_the_release_of_one_hold_leave_one_pending_request()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CommandRaceScenario.Create(fixture, ct);
        await scenario.Prepare(new EnsureInitialStaffMemberCommand("ana", "Ana"), ct);
        await scenario.Prepare(new RegisterStaffMemberCommand(Guid.CreateVersion7(), "bruno", "Bruno", StaffRole.Admin, true, "ana"), ct);
        var (documentId, holdId) = await scenario.PlaceHold(ct);

        // Act
        var raced = await scenario.Race(
            [ReleaseRequests],
            new ReleaseDocumentHoldCommand(documentId, holdId, Guid.CreateVersion7(), "reason.first", CommandRaceScenario.Actor("ana")),
            new ReleaseDocumentHoldCommand(documentId, holdId, Guid.CreateVersion7(), "reason.second", CommandRaceScenario.Actor("bruno")),
            ct);
        var (released, requests, _) = await scenario.ReadHoldRelease(documentId, holdId, ct);

        // Assert
        raced.Where(error => error is null).ShouldHaveSingleItem();
        raced.Where(error => error is not null).ShouldHaveSingleItem().ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
        released.ShouldBeFalse();
        requests.ShouldBe(1);
    }

    [Fact]
    public async Task The_same_release_request_sent_twice_at_once_is_reported_as_already_created()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CommandRaceScenario.Create(fixture, ct);
        await scenario.Prepare(new EnsureInitialStaffMemberCommand("ana", "Ana"), ct);
        var (documentId, holdId) = await scenario.PlaceHold(ct);
        var command = new ReleaseDocumentHoldCommand(documentId, holdId, Guid.CreateVersion7(), "reason.first", CommandRaceScenario.Actor("ana"));
        var repeat = command with
        {
        };

        // Act
        var raced = await scenario.Race([ReleaseRequests], command, repeat, ct);
        var (released, requests, _) = await scenario.ReadHoldRelease(documentId, holdId, ct);

        // Assert
        raced.Where(error => error is null).ShouldHaveSingleItem();
        raced.Where(error => error is not null).ShouldHaveSingleItem().ShouldBe(CreationResults.AlreadyCreated().ErrorDetails);
        released.ShouldBeTrue();
        requests.ShouldBe(1);
    }
}
