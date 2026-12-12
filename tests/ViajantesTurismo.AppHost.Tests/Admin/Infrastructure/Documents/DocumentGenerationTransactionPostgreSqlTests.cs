using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SharedKernel.Idempotency;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, ViajantesTurismo.Admin.Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class DocumentGenerationTransactionPostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    [Theory]
    [InlineData(DocumentAuditOperation.Generate, DocumentAuditReasonCode.BookingNotFound)]
    [InlineData(DocumentAuditOperation.Regenerate, DocumentAuditReasonCode.DocumentNotFound)]
    public async Task Missing_generation_source_keeps_the_key_unclaimed_and_persists_one_rejection(
        DocumentAuditOperation operation,
        DocumentAuditReasonCode reason)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var id = Guid.CreateVersion7();
        var key = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var auditContext = DocumentDraftInfrastructureTestData.CreateAuditContext();
        var scope = operation == DocumentAuditOperation.Generate
            ? new GenerateContractDraftCommand(id, auditContext, key).Scope
            : new RegenerateDocumentDraftCommand(id, auditContext, key).Scope;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var existing = DocumentDraftInfrastructureTestData.CreateDraft(TimeProvider.System.GetUtcNow().UtcDateTime);
        await scenario.Seed(existing);

        // Act
        var result = await scenario.GenerateDocument(operation, id, auditContext, key, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        var state = await scenario.GetIdempotencyState(scope, key, ct);
        state.ShouldBeNull();
        var audits = await scenario.GetDocumentAuditsForCorrelation(auditContext.CorrelationId, ct);
        var rejection = audits.ShouldHaveSingleItem();
        rejection.Operation.ShouldBe(operation);
        rejection.Outcome.ShouldBe(DocumentAuditOutcome.Rejected);
        rejection.ReasonCode.ShouldBe(reason);
        rejection.DocumentId.ShouldBeNull();
        rejection.DocumentRevision.ShouldBeNull();
        Guid? expectedBookingId = operation == DocumentAuditOperation.Generate ? id : null;
        rejection.BookingId.ShouldBe(expectedBookingId);
    }

    [Theory]
    [InlineData(DocumentAuditOperation.Generate, false)]
    [InlineData(DocumentAuditOperation.Regenerate, true)]
    public async Task Missing_bound_customer_leaves_the_reviewed_revision_and_rejects_before_claiming(
        DocumentAuditOperation operation, bool missingCompanion)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var (bookingId, principalId, companionId) = await scenario.SeedConfirmedDoubleBooking(now, ct);
        await scenario.SeedDocumentBranding(ct);
        var setupAudit = DocumentDraftInfrastructureTestData.CreateAuditContext();
        var initialDraft = await scenario.GenerateDocument(
            DocumentAuditOperation.Generate, bookingId, setupAudit, IdempotencyKey.From(Guid.CreateVersion7().ToString("N")), ct);
        initialDraft.IsSuccess.ShouldBeTrue();
        var documentId = initialDraft.Value;
        var reviewed = await scenario.BeginReview(new BeginDocumentReviewCommand(documentId, setupAudit), ct);
        reviewed.IsSuccess.ShouldBeTrue();
        var initialProjection = await scenario.GetDocumentProjectionById(documentId, ct);
        initialProjection.ShouldNotBeNull();
        initialProjection.ReviewFreshnessWarnings.ShouldBe(DocumentReviewFreshnessWarningsDto.None);

        var missingCustomerId = missingCompanion ? companionId : principalId;
        await scenario.DeleteCustomerRow(missingCustomerId, ct);
        var key = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var auditContext = DocumentAuditContext.Create(setupAudit.ActorId, Guid.CreateVersion7().ToString("N")).Value;
        var generating = operation == DocumentAuditOperation.Generate;
        var resourceId = generating ? bookingId : documentId;
        var scope = generating
            ? new GenerateContractDraftCommand(resourceId, auditContext, key).Scope
            : new RegenerateDocumentDraftCommand(resourceId, auditContext, key).Scope;

        // Act
        var result = await scenario.GenerateDocument(operation, resourceId, auditContext, key, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        var expectedError = CustomerErrors.CustomerNotFound().ErrorDetails;
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(expectedError?.Detail);
        var state = await scenario.GetIdempotencyState(scope, key, ct);
        state.ShouldBeNull();
        var documents = await scenario.GetDocuments(ct);
        var stored = documents.ShouldHaveSingleItem();
        stored.Id.ShouldBe(documentId);
        stored.Revision.ShouldBe(initialProjection.Revision);
        stored.Status.ShouldBe(DocumentStatus.InReview);
        var projection = await scenario.GetDocumentProjectionById(documentId, ct);
        projection.ShouldNotBeNull().ReviewFreshnessWarnings.ShouldBe(DocumentReviewFreshnessWarningsDto.SourceUnavailable);

        var audits = await scenario.GetDocumentAuditsForCorrelation(auditContext.CorrelationId, ct);
        var rejection = audits.ShouldHaveSingleItem();
        rejection.Operation.ShouldBe(operation);
        rejection.Outcome.ShouldBe(DocumentAuditOutcome.Rejected);
        rejection.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        rejection.ActorId.ShouldBe(auditContext.ActorId);
        rejection.BookingId.ShouldBe(bookingId);
        Guid? expectedDocumentId = generating ? null : documentId;
        int? expectedRevision = generating ? null : stored.Revision;
        rejection.DocumentId.ShouldBe(expectedDocumentId);
        rejection.DocumentRevision.ShouldBe(expectedRevision);
        var metadata = JsonSerializer.Serialize(rejection);
        var customerId = missingCustomerId.ToString("D");
        metadata.ShouldNotContain(customerId, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(DocumentAuditOperation.Generate)]
    [InlineData(DocumentAuditOperation.Regenerate)]
    public async Task Audit_insert_failure_rolls_back_the_document_and_retains_the_processing_claim(
        DocumentAuditOperation operation)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var key = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var auditContext = DocumentDraftInfrastructureTestData.CreateAuditContext();
        var nextAttemptContext = DocumentDraftInfrastructureTestData.CreateAuditContext();
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var id = operation == DocumentAuditOperation.Generate
            ? await scenario.SeedConfirmedBooking(now, ct)
            : (await scenario.SeedReviewedDraft(now, ct)).Id;
        await scenario.SeedDocumentBranding(ct);
        var documentsBeforeFailure = await scenario.GetDocuments(ct);
        var scope = operation == DocumentAuditOperation.Generate
            ? new GenerateContractDraftCommand(id, auditContext, key).Scope
            : new RegenerateDocumentDraftCommand(id, auditContext, key).Scope;
        await scenario.InstallAuditInsertFailure(ct);

        // Act
        Func<Task> fail = async () => _ = await scenario.GenerateDocument(operation, id, auditContext, key, ct);
        _ = await fail.ShouldThrow<DbUpdateException>();
        var stateAfterFailure = await scenario.GetIdempotencyState(scope, key, ct);
        var documentsAfterFailure = await scenario.GetDocuments(ct);
        var auditsAfterFailure = await scenario.GetDocumentAuditsForCorrelation(auditContext.CorrelationId, ct);
        await scenario.RestoreAuditInserts(ct);
        var nextAttempt = await scenario.GenerateDocument(operation, id, nextAttemptContext, key, ct);

        // Assert
        stateAfterFailure.ShouldBe("Started");
        documentsAfterFailure.Select(document => document.Id).ShouldBe(documentsBeforeFailure.Select(document => document.Id));
        auditsAfterFailure.ShouldBeEmpty();
        nextAttempt.Status.ShouldBe(ResultStatus.Conflict);
        var audits = await scenario.GetDocumentAuditsForCorrelation(nextAttemptContext.CorrelationId, ct);
        var rejection = audits.ShouldHaveSingleItem();
        rejection.Operation.ShouldBe(operation);
        rejection.Outcome.ShouldBe(DocumentAuditOutcome.Rejected);
        rejection.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
    }
}
