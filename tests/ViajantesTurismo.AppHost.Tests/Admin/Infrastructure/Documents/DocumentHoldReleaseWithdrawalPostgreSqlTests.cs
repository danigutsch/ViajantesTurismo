using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, ViajantesTurismo.Admin.Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class DocumentHoldReleaseWithdrawalPostgreSqlTests(PostgreSqlTestServerFixture fixture) : IAsyncLifetime, IClassFixture<PostgreSqlTestServerFixture>
{
    private const string Requester = "actor-0001";
    private const string SecondMember = "actor-0002";

    private PostgreSqlDocumentStoreScenario? scenario;
    private DocumentHoldPostgreSqlHarness? harness;

    private PostgreSqlDocumentStoreScenario Scenario =>
        scenario ?? throw new InvalidOperationException("Test scenario is not initialized.");

    private DocumentHoldPostgreSqlHarness Harness =>
        harness ?? throw new InvalidOperationException("Test harness is not initialized.");

    public async ValueTask InitializeAsync()
    {
        scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, TestContext.Current.CancellationToken);
        harness = DocumentHoldPostgreSqlHarness.Create(scenario.ConnectionString);
    }

    public async ValueTask DisposeAsync()
    {
        if (harness is not null)
        {
            await harness.DisposeAsync();
        }

        if (scenario is not null)
        {
            await scenario.DisposeAsync();
        }
    }

    [Fact]
    public async Task A_withdrawn_release_request_is_removed_with_its_audit_and_a_new_one_can_be_requested()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var lineage = DocumentInfrastructureTestData.CreateDocument(TimeProvider.System.GetUtcNow());
        var documentId = lineage.Latest().Id;
        await Scenario.Seed(lineage);
        await Harness.SeedStaff([Requester, SecondMember], ct);
        var holdId = await Harness.Place(documentId, ct);
        var requested = await Harness.TryRelease(documentId, holdId, Requester, ct);
        var pendingBefore = await Harness.Get(documentId, holdId, ct);

        // Act
        var withdrawn = await Harness.TryWithdrawRelease(documentId, holdId, Requester, ct);
        var storedAfterWithdrawal = await Harness.CountReleaseRequests(holdId, ct);
        var secondWithdrawal = await Harness.TryWithdrawRelease(documentId, holdId, SecondMember, ct);
        var requestedAgain = await Harness.TryRelease(documentId, holdId, SecondMember, ct);
        var pendingAfter = await Harness.Get(documentId, holdId, ct);

        // Assert
        requested.IsSuccess.ShouldBeTrue();
        pendingBefore.Value.PendingRelease.ShouldNotBeNull().ProposedBy.ShouldBe(Requester);
        withdrawn.IsSuccess.ShouldBeTrue();
        withdrawn.Value.IsReleased.ShouldBeFalse();
        storedAfterWithdrawal.ShouldBe(0);
        secondWithdrawal.Status.ShouldBe(ResultStatus.Conflict);
        requestedAgain.IsSuccess.ShouldBeTrue();
        var pending = pendingAfter.Value.PendingRelease.ShouldNotBeNull();
        pending.ProposedBy.ShouldBe(SecondMember);
        pendingAfter.Value.IsRestraining.ShouldBeTrue();
        var records = await Scenario.GetDocumentAuditsForDocument(documentId, ct);
        records.Select(record => (record.Operation, record.Outcome, record.ReasonCode)).ShouldBe(
        [
            (DocumentAuditOperation.PlaceHold, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualHoldPlacement),
            (DocumentAuditOperation.ProposeHoldRelease, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualHoldReleaseProposal),
            (DocumentAuditOperation.WithdrawHoldRelease, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualHoldReleaseWithdrawal),
            (DocumentAuditOperation.WithdrawHoldRelease, DocumentAuditOutcome.Rejected, DocumentAuditReasonCode.StateConflict),
            (DocumentAuditOperation.ProposeHoldRelease, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualHoldReleaseProposal),
        ]);
        records.All(record => record.HoldId == holdId).ShouldBeTrue();
    }
}
