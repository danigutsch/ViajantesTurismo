using System.Text.Json;
using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, ViajantesTurismo.Admin.Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class DocumentStaffMutationTransactionPostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task An_unknown_field_records_rejection_metadata_without_the_field_or_its_value()
    {
        // Arrange
        const string field = "synthetic-traveler@example.test";
        const string value = "SYNTHETIC_DOCUMENT_MEDICAL_NOTE";
        var ct = TestContext.Current.CancellationToken;
        var document = DocumentInfrastructureTestData.CreateDocument(TimeProvider.System.GetUtcNow());
        var context = DocumentInfrastructureTestData.CreateAuditContext();
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await scenario.Seed(document);

        // Act
        var result = await scenario.UpdateField(new UpdateDocumentFieldCommand(document.Latest().Id, field, value, context), ct);
        var audits = await scenario.GetDocumentAuditsForCorrelation(context.CorrelationId, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        var rejection = audits.ShouldHaveSingleItem();
        rejection.DocumentId.ShouldBe(document.Latest().Id);
        rejection.Operation.ShouldBe(DocumentAuditOperation.UpdateField);
        rejection.Outcome.ShouldBe(DocumentAuditOutcome.Rejected);
        rejection.ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
        var metadata = JsonSerializer.Serialize(rejection);
        metadata.ShouldNotContain(field, StringComparison.Ordinal);
        metadata.ShouldNotContain(value, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(DocumentAuditOperation.UpdateField, ResultStatus.Conflict, DocumentAuditReasonCode.StateConflict)]
    [InlineData(DocumentAuditOperation.Approve, ResultStatus.Conflict, DocumentAuditReasonCode.StateConflict)]
    [InlineData(DocumentAuditOperation.Void, ResultStatus.Invalid, DocumentAuditReasonCode.ValidationRejected)]
    public async Task Rejected_document_mutation_preserves_the_document_and_records_the_rejection(
        DocumentAuditOperation operation,
        ResultStatus expectedStatus,
        DocumentAuditReasonCode expectedReasonCode)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var document = DocumentInfrastructureTestData.CreateFinalizedDocument(TimeProvider.System.GetUtcNow());
        var auditContext = DocumentInfrastructureTestData.CreateAuditContext();
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await scenario.Seed(document);

        // Act
        var result = await scenario.MutateDocument(operation, document.Latest().Id, auditContext, (DocumentVoidReason)99, ct);

        // Assert
        result.Status.ShouldBe(expectedStatus);
        var persisted = await scenario.GetRevision(document.Latest().Id, ct);
        persisted.ShouldNotBeNull().Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        var audits = await scenario.GetDocumentAuditsForCorrelation(auditContext.CorrelationId, ct);
        var rejection = audits.ShouldHaveSingleItem();
        rejection.Operation.ShouldBe(operation);
        rejection.Outcome.ShouldBe(DocumentAuditOutcome.Rejected);
        rejection.ReasonCode.ShouldBe(expectedReasonCode);
        rejection.DocumentId.ShouldBe(document.Latest().Id);
        rejection.BookingId.ShouldBe(document.BookingId);
        rejection.DocumentRevision.ShouldBe(1);
        JsonSerializer.Serialize(rejection).ShouldNotContain(PostgreSqlDocumentStoreScenario.StaffOverride, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(DocumentAuditOperation.UpdateField)]
    [InlineData(DocumentAuditOperation.Approve)]
    [InlineData(DocumentAuditOperation.Void)]
    public async Task Missing_document_persists_one_redacted_staff_mutation_rejection(DocumentAuditOperation operation)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var existing = DocumentInfrastructureTestData.CreateDocument(TimeProvider.System.GetUtcNow());
        var auditContext = DocumentInfrastructureTestData.CreateAuditContext();
        var missingId = Guid.CreateVersion7();
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await scenario.Seed(existing);

        // Act
        var result = await scenario.MutateDocument(operation, missingId, auditContext, DocumentVoidReason.AdministrativeVoid, ct);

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
    [InlineData(DocumentAuditOperation.UpdateField, DocumentLifecycleStatus.InReview, DocumentAuditReasonCode.ManualOperation)]
    [InlineData(DocumentAuditOperation.Void, DocumentLifecycleStatus.Voided, DocumentAuditReasonCode.ManualVoid)]
    public async Task Successful_staff_mutation_commits_the_status_and_audit(
        DocumentAuditOperation operation,
        DocumentLifecycleStatus expectedStatus,
        DocumentAuditReasonCode expectedReason)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var now = TimeProvider.System.GetUtcNow();
        var document = operation == DocumentAuditOperation.Void
            ? DocumentInfrastructureTestData.CreateFinalizedDocument(now)
            : DocumentInfrastructureTestData.CreateDocument(now);
        if (operation == DocumentAuditOperation.UpdateField)
        {
            document.BeginReview(document.Latest().Id, now).IsSuccess.ShouldBeTrue();
            document.Lineage.ClearPendingAuditEntries();
        }

        var auditContext = DocumentInfrastructureTestData.CreateAuditContext();
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await scenario.Seed(document);

        // Act
        var result = await scenario.MutateDocument(operation, document.Latest().Id, auditContext, DocumentVoidReason.AdministrativeVoid, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var persisted = await scenario.GetRevision(document.Latest().Id, ct);
        persisted.ShouldNotBeNull().Status.ShouldBe(expectedStatus);
        var audits = await scenario.GetDocumentAuditsForCorrelation(auditContext.CorrelationId, ct);
        var audit = audits.ShouldHaveSingleItem();
        audit.Operation.ShouldBe(operation);
        audit.Outcome.ShouldBe(DocumentAuditOutcome.Succeeded);
        audit.ReasonCode.ShouldBe(expectedReason);
        audit.DocumentId.ShouldBe(document.Latest().Id);
    }

    [Fact]
    public async Task Approval_commits_the_currently_reviewed_document_and_audit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var auditContext = DocumentInfrastructureTestData.CreateAuditContext();
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var document = await scenario.SeedReviewedDocument(TimeProvider.System.GetUtcNow(), ct);

        // Act
        var result = await scenario.MutateDocument(
            DocumentAuditOperation.Approve, document.Latest().Id, auditContext, DocumentVoidReason.AdministrativeVoid, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var persisted = await scenario.GetRevision(document.Latest().Id, ct);
        persisted.ShouldNotBeNull().Status.ShouldBe(DocumentLifecycleStatus.Approved);
        var audits = await scenario.GetDocumentAuditsForCorrelation(auditContext.CorrelationId, ct);
        var audit = audits.ShouldHaveSingleItem();
        audit.Operation.ShouldBe(DocumentAuditOperation.Approve);
        audit.Outcome.ShouldBe(DocumentAuditOutcome.Succeeded);
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.ManualOperation);
    }
}
