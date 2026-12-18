using SharedKernel.Mediator;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Concurrency;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Privacy;

/// <summary>Proves that of two concurrent decisions on one data-subject request only one is stored and audited.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class SubjectRequestRacePostgreSqlTests(AppHostPostgreSqlFixture fixture) : IClassFixture<AppHostPostgreSqlFixture>
{
    private const string Cases = "privacy.subject_requests";

    [Fact]
    public async Task An_erasure_is_not_both_approved_and_rejected()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CommandRaceScenario.Create(fixture, ct);
        await scenario.Prepare(new EnsureInitialStaffMemberCommand("ana", "Ana"), ct);
        await scenario.Prepare(new RegisterStaffMemberCommand(Guid.CreateVersion7(), "bruno", "Bruno", StaffRole.Admin, true, "ana"), ct);
        await scenario.Session.CompleteWithNotes(scenario.BookingId, ct);
        var caseId = await scenario.Session.OpenVerified(ContractConstants.SubjectRequestKindErasure, scenario.CustomerId, ct);
        await scenario.Prepare(new RequestSubjectErasureCommand(caseId, "ana"), ct);
        var rejection = new RejectSubjectRequestCommand(caseId, new RejectSubjectRequestDto { ReasonCode = "withdrawn" }, "ana");

        // Act
        var raced = await scenario.Race([Cases], new ApproveSubjectErasureCommand(caseId, "bruno"), rejection, ct);
        var stored = await scenario.Session.Find(caseId, ct);
        var actions = await scenario.Session.AuditActions(caseId, ct);
        var (_, anonymizedAt, _) = await scenario.Session.ReadSubject(scenario.CustomerId, scenario.BookingId, ct);
        var approved = raced[0] is null;

        // Assert
        raced.Where(error => error is null).ShouldHaveSingleItem();
        raced.Where(error => error is not null).ShouldHaveSingleItem().ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
        var decision = approved ? SubjectRequestAction.ErasureCompleted : SubjectRequestAction.Rejected;
        actions.ShouldBe([SubjectRequestAction.Opened, SubjectRequestAction.IdentityVerified, SubjectRequestAction.ErasureRequested, decision]);
        stored.ShouldNotBeNull().Status.ShouldBe(approved ? nameof(SubjectRequestStatus.Completed) : nameof(SubjectRequestStatus.Rejected));
        anonymizedAt.HasValue.ShouldBe(approved);
    }

    [Fact]
    public async Task An_identity_is_verified_once()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CommandRaceScenario.Create(fixture, ct);
        var caseId = Guid.CreateVersion7();
        var input = new CreateSubjectRequestDto
        {
            Id = caseId,
            Kind = ContractConstants.SubjectRequestKindAccess,
            SubjectCustomerId = scenario.CustomerId,
            CaseReference = "case-raced",
            ReceivedAt = TimeProvider.System.GetUtcNow().AddDays(-1),
        };
        await scenario.Prepare(new OpenSubjectRequestCommand(input, "ana"), ct);
        var evidence = new VerifySubjectIdentityDto { Method = ContractConstants.SubjectVerificationKnownContactChannel, VerificationReference = "evidence-1" };

        // Act
        var raced = await scenario.Race(
            [Cases], new VerifySubjectIdentityCommand(caseId, evidence, "ana"), new VerifySubjectIdentityCommand(caseId, evidence, "bruno"), ct);
        var actions = await scenario.Session.AuditActions(caseId, ct);

        // Assert
        raced.Where(error => error is null).ShouldHaveSingleItem();
        raced.Where(error => error is not null).ShouldHaveSingleItem().ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
        actions.ShouldBe([SubjectRequestAction.Opened, SubjectRequestAction.IdentityVerified]);
    }
}
