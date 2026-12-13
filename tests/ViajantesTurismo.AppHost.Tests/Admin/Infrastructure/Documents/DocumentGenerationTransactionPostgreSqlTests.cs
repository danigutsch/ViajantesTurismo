using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SharedKernel.DocumentWorkflow;
using SharedKernel.Idempotency;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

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
        var auditContext = DocumentInfrastructureTestData.CreateAuditContext();
        var scope = operation == DocumentAuditOperation.Generate
            ? new GenerateContractDraftCommand(id, auditContext, key).Scope
            : new RegenerateDocumentDraftCommand(id, auditContext, key).Scope;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var existing = DocumentInfrastructureTestData.CreateDocument(TimeProvider.System.GetUtcNow());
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
        var setupAudit = DocumentInfrastructureTestData.CreateAuditContext();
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
        var documents = await scenario.GetRevisions(ct);
        var stored = documents.ShouldHaveSingleItem();
        stored.Id.ShouldBe(documentId);
        stored.Number.ShouldBe(initialProjection.Revision);
        stored.Status.ShouldBe(DocumentLifecycleStatus.InReview);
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
        int? expectedRevision = generating ? null : stored.Number;
        rejection.DocumentId.ShouldBe(expectedDocumentId);
        rejection.DocumentRevision.ShouldBe(expectedRevision);
        var metadata = JsonSerializer.Serialize(rejection);
        var customerId = missingCustomerId.ToString("D");
        metadata.ShouldNotContain(customerId, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(DocumentAuditOperation.Generate)]
    [InlineData(DocumentAuditOperation.Regenerate)]
    public async Task A_generation_that_fails_after_its_claim_frees_the_key_for_the_next_attempt(DocumentAuditOperation operation)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var key = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var auditContext = DocumentInfrastructureTestData.CreateAuditContext();
        var retryContext = DocumentAuditContext.Create(auditContext.ActorId, Guid.CreateVersion7().ToString("N")).Value;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var now = TimeProvider.System.GetUtcNow();
        var id = operation == DocumentAuditOperation.Generate
            ? await scenario.SeedConfirmedBooking(now.UtcDateTime, ct)
            : (await scenario.SeedReviewedDocument(now, ct)).Latest().Id;
        await scenario.SeedDocumentBranding(ct);
        var revisionsBeforeFailure = await scenario.GetRevisions(ct);
        var scope = operation == DocumentAuditOperation.Generate
            ? new GenerateContractDraftCommand(id, auditContext, key).Scope
            : new RegenerateDocumentDraftCommand(id, auditContext, key).Scope;
        await scenario.InstallAuditInsertFailure(ct);

        // Act
        Func<Task> fail = async () => _ = await scenario.GenerateDocument(operation, id, auditContext, key, ct);
        _ = await fail.ShouldThrow<DbUpdateException>();
        var stateAfterFailure = await scenario.GetIdempotencyState(scope, key, ct);
        var revisionsAfterFailure = await scenario.GetRevisions(ct);
        var auditsAfterFailure = await scenario.GetDocumentAuditsForCorrelation(auditContext.CorrelationId, ct);
        await scenario.RestoreAuditInserts(ct);
        var retry = await scenario.GenerateDocument(operation, id, retryContext, key, ct);
        var replay = await scenario.GenerateDocument(operation, id, retryContext, key, ct);
        var revisionsAfterRetry = await scenario.GetRevisions(ct);
        var stateAfterRetry = await scenario.GetIdempotencyState(scope, key, ct);

        // Assert
        stateAfterFailure.ShouldBeNull();
        revisionsAfterFailure.Select(revision => revision.Id).ShouldBe(revisionsBeforeFailure.Select(revision => revision.Id));
        auditsAfterFailure.ShouldBeEmpty();
        retry.IsSuccess.ShouldBeTrue();
        replay.Value.ShouldBe(retry.Value);
        revisionsAfterRetry.Length.ShouldBe(revisionsBeforeFailure.Length + 1);
        stateAfterRetry.ShouldBe("Completed");
        var audits = await scenario.GetDocumentAuditsForCorrelation(retryContext.CorrelationId, ct);
        var success = audits.ShouldHaveSingleItem();
        success.Operation.ShouldBe(operation);
        success.Outcome.ShouldBe(DocumentAuditOutcome.Succeeded);
        success.DocumentId.ShouldBe(retry.Value);
    }

    [Fact]
    public async Task A_generation_refused_after_its_claim_keeps_the_rejection_audit_and_frees_the_key()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var bookingId = await scenario.SeedConfirmedBooking(TimeProvider.System.GetUtcNow().UtcDateTime, ct);
        var auditContext = DocumentInfrastructureTestData.CreateAuditContext();
        var retryContext = DocumentAuditContext.Create(auditContext.ActorId, Guid.CreateVersion7().ToString("N")).Value;
        var key = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        var scope = new GenerateContractDraftCommand(bookingId, auditContext, key).Scope;

        // Act
        var refused = await scenario.GenerateDocument(DocumentAuditOperation.Generate, bookingId, auditContext, key, ct);
        var stateAfterRefusal = await scenario.GetIdempotencyState(scope, key, ct);
        await scenario.SeedDocumentBranding(ct);
        var retry = await scenario.GenerateDocument(DocumentAuditOperation.Generate, bookingId, retryContext, key, ct);

        // Assert
        refused.IsFailure.ShouldBeTrue();
        stateAfterRefusal.ShouldBeNull();
        var refusalAudits = await scenario.GetDocumentAuditsForCorrelation(auditContext.CorrelationId, ct);
        var rejection = refusalAudits.ShouldHaveSingleItem();
        rejection.Operation.ShouldBe(DocumentAuditOperation.Generate);
        rejection.Outcome.ShouldBe(DocumentAuditOutcome.Rejected);
        rejection.ReasonCode.ShouldBe(DocumentAuditReasonCode.BrandingUnavailable);
        rejection.BookingId.ShouldBe(bookingId);
        retry.IsSuccess.ShouldBeTrue();
    }
}
