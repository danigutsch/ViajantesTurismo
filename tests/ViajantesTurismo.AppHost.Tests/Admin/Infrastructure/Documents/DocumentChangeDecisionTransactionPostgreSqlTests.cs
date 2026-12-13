using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, ViajantesTurismo.Admin.Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class DocumentChangeDecisionTransactionPostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    [Theory]
    [InlineData(DocumentAuditOperation.RequestChanges)]
    [InlineData(DocumentAuditOperation.AcknowledgeChanges)]
    public async Task Rejected_change_decision_preserves_the_document_and_persists_one_audit(DocumentAuditOperation operation)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var document = DocumentInfrastructureTestData.CreateFinalizedDocument(TimeProvider.System.GetUtcNow());
        var auditContext = DocumentInfrastructureTestData.CreateAuditContext();
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await scenario.Seed(document);

        // Act
        var result = await scenario.DecideDocumentChanges(operation, document.Latest().Id, auditContext, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        var persisted = await scenario.GetRevision(document.Latest().Id, ct);
        persisted.ShouldNotBeNull().Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        var audits = await scenario.GetDocumentAuditsForCorrelation(auditContext.CorrelationId, ct);
        var rejection = audits.ShouldHaveSingleItem();
        rejection.Operation.ShouldBe(operation);
        rejection.Outcome.ShouldBe(DocumentAuditOutcome.Rejected);
        rejection.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        rejection.DocumentId.ShouldBe(document.Latest().Id);
        rejection.BookingId.ShouldBe(document.BookingId);
        rejection.DocumentRevision.ShouldBe(1);
    }

    [Theory]
    [InlineData(DocumentAuditOperation.RequestChanges)]
    [InlineData(DocumentAuditOperation.AcknowledgeChanges)]
    public async Task Missing_document_for_a_change_decision_persists_one_redacted_rejection(DocumentAuditOperation operation)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var auditContext = DocumentInfrastructureTestData.CreateAuditContext();
        var missingDocumentId = Guid.CreateVersion7();
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var existing = DocumentInfrastructureTestData.CreateDocument(TimeProvider.System.GetUtcNow());
        await scenario.Seed(existing);

        // Act
        var result = await scenario.DecideDocumentChanges(operation, missingDocumentId, auditContext, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        var audits = await scenario.GetDocumentAuditsForCorrelation(auditContext.CorrelationId, ct);
        var rejection = audits.ShouldHaveSingleItem();
        rejection.Operation.ShouldBe(operation);
        rejection.Outcome.ShouldBe(DocumentAuditOutcome.Rejected);
        rejection.ReasonCode.ShouldBe(DocumentAuditReasonCode.DocumentNotFound);
        rejection.ActorId.ShouldBe(auditContext.ActorId);
        rejection.DocumentId.ShouldBeNull();
        rejection.BookingId.ShouldBeNull();
        rejection.DocumentRevision.ShouldBeNull();
    }

    [Theory]
    [InlineData(DocumentAuditOperation.RequestChanges, DocumentLifecycleStatus.ChangesRequested, true, DocumentAuditReasonCode.ManualOperation)]
    [InlineData(DocumentAuditOperation.AcknowledgeChanges, DocumentLifecycleStatus.InReview, false, DocumentAuditReasonCode.ManualAcknowledgement)]
    public async Task Successful_change_decision_commits_the_mutation_and_its_audit(
        DocumentAuditOperation operation,
        DocumentLifecycleStatus expectedStatus,
        bool requiresManualReview,
        DocumentAuditReasonCode expectedReasonCode)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var now = TimeProvider.System.GetUtcNow();
        var auditContext = DocumentAuditContext.Create("review-actor", Guid.CreateVersion7().ToString("N")).Value;
        var document = DocumentInfrastructureTestData.CreateDocument(now);
        var replacement = document.Regenerated(
            document.Latest().Id, now, DocumentInfrastructureTestData.CreateDraft(document.Lineage.SourceId, "2"));
        document.BeginReview(replacement.Id, now).IsSuccess.ShouldBeTrue();
        document.Lineage.ClearPendingAuditEntries();
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await scenario.Seed(document);

        // Act
        var result = await scenario.DecideDocumentChanges(operation, replacement.Id, auditContext, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var stored = await scenario.GetDocument(replacement.Id, ct);
        var updated = stored.ShouldNotBeNull();
        updated.Revision(replacement.Id).Status.ShouldBe(expectedStatus);
        updated.GetFacts(replacement.Id).ShouldNotBeNull().RequiresManualReview.ShouldBe(requiresManualReview);
        var audits = await scenario.GetDocumentAuditsForCorrelation(auditContext.CorrelationId, ct);
        var audit = audits.ShouldHaveSingleItem();
        audit.Operation.ShouldBe(operation);
        audit.Outcome.ShouldBe(DocumentAuditOutcome.Succeeded);
        audit.ReasonCode.ShouldBe(expectedReasonCode);
        audit.DocumentId.ShouldBe(replacement.Id);
    }
}
