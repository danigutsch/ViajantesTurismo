using SharedKernel.Idempotency;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Protects which inputs identify a document command and how a repeated key is answered and audited.</summary>
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentCommandIdempotencyTests
{
    private static readonly string RequestFingerprint =
        DocumentCommandIdempotency.CreateRequestFingerprint("tour-service-contract", "1");

    [Fact]
    public async Task A_generated_document_completes_the_key_with_the_request_fingerprint_and_its_lineage_as_owner()
    {
        // Arrange
        var store = new CapturingNewIdempotencyStore();
        var command = DocumentCommandTestData.CreateCommand();
        var documentId = Guid.CreateVersion7();
        var lineageId = Guid.CreateVersion7();

        // Act
        var result = await DocumentIdempotencyTestData.Over(store).Execute(
            command, DocumentCommandTestData.OperationOf(command, lineageId), _ => ValueTask.FromResult(Result.Ok(documentId)), TestContext.Current.CancellationToken);

        // Assert
        result.Value.ShouldBe(documentId);
        var operation = new IdempotencyOperation(command.Scope, DocumentCommandIdempotency.DigestKey(command.IdempotencyKey));
        store.StartedOperation.ShouldBe(operation);
        store.CompletedOperation.ShouldBe(operation);
        store.StartedRetentionOwner.ShouldBe(lineageId.ToString("N"));
        store.ResultFingerprint.ShouldBe($"{RequestFingerprint}:{documentId}");
        command.TakeRejectionAudit().ShouldBeNull();
    }

    [Fact]
    public async Task A_failed_generation_completes_no_key_and_keeps_its_own_rejection_evidence()
    {
        // Arrange
        var store = new CapturingNewIdempotencyStore();
        var command = DocumentCommandTestData.CreateCommand();
        var rejection = new DocumentRejectionAudit(DocumentAuditReasonCode.BookingNotFound);

        // Act
        var result = await DocumentIdempotencyTestData.Over(store).Execute(
            command,
            DocumentCommandTestData.OperationOf(command),
            _ =>
            {
                command.DeferRejectionAudit(rejection);
                return ValueTask.FromResult(Result.Conflict<Guid>("Document work failed."));
            },
            TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("Document work failed.");
        store.CompletionCount.ShouldBe(0);
        command.TakeRejectionAudit().ShouldBeSameAs(rejection);
    }

    [Fact]
    public async Task A_canceled_generation_completes_no_key()
    {
        // Arrange
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var store = new CapturingNewIdempotencyStore();
        var command = DocumentCommandTestData.CreateCommand();

        // Act
        Func<Task> execute = async () => await DocumentIdempotencyTestData.Over(store).Execute(
            command,
            DocumentCommandTestData.OperationOf(command),
            async _ =>
            {
                await cancellation.CancelAsync();
                return Result.Ok(Guid.CreateVersion7());
            },
            cancellation.Token);

        // Assert
        (await execute.ShouldThrow<OperationCanceledException>()).CancellationToken.ShouldBe(cancellation.Token);
        store.CompletionCount.ShouldBe(0);
        command.TakeRejectionAudit().ShouldBeNull();
    }

    [Fact]
    public async Task A_repeated_request_returns_the_stored_document_without_generating_another()
    {
        // Arrange
        var command = DocumentCommandTestData.CreateCommand();
        var documentId = Guid.CreateVersion7();
        var idempotency = DocumentIdempotencyTestData.CreateCompleted(
            command.Scope, DocumentCommandIdempotency.DigestKey(command.IdempotencyKey), documentId, RequestFingerprint);

        // Act
        var result = await idempotency.Execute(command, DocumentCommandTestData.OperationOf(command), DocumentCommandTestData.RefuseToGenerate, TestContext.Current.CancellationToken);

        // Assert
        result.Value.ShouldBe(documentId);
        command.TakeRejectionAudit().ShouldBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0000:11111111-1111-1111-1111-111111111111")]
    public async Task A_key_of_another_request_is_a_conflict_with_rejection_evidence(string? storedOutcome)
    {
        // Arrange
        var command = DocumentCommandTestData.CreateCommand();
        var idempotency = DocumentIdempotencyTestData.CreateCompletedWithFingerprint(
            command.Scope, DocumentCommandIdempotency.DigestKey(command.IdempotencyKey), storedOutcome);

        // Act
        var result = await idempotency.Execute(command, DocumentCommandTestData.OperationOf(command), DocumentCommandTestData.RefuseToGenerate, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
    }

    [Fact]
    public async Task A_key_that_another_request_processes_is_a_concurrency_conflict()
    {
        // Arrange
        var command = DocumentCommandTestData.CreateCommand();
        var idempotency = DocumentIdempotencyTestData.CreateStarted(
            command.Scope, DocumentCommandIdempotency.DigestKey(command.IdempotencyKey));

        // Act
        var result = await idempotency.Execute(command, DocumentCommandTestData.OperationOf(command), DocumentCommandTestData.RefuseToGenerate, TestContext.Current.CancellationToken);

        // Assert
        result.ErrorDetails.ShouldNotBeNull().Code.ShouldBe(ResultErrorCodes.ConcurrencyConflict);
        command.TakeRejectionAudit().ShouldBe(new DocumentRejectionAudit(DocumentAuditReasonCode.StateConflict, BookingId: command.BookingId));
    }

    [Fact]
    public async Task A_missing_key_or_audit_context_is_invalid_before_the_key_is_claimed()
    {
        // Arrange
        var withoutKey = new GenerateContractDraftCommand(Guid.CreateVersion7(), DocumentAuditTestData.CreateContext(), default);
        var withoutContext = new GenerateContractDraftCommand(
            Guid.CreateVersion7(), null!, IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));
        var idempotency = DocumentIdempotencyTestData.Over(new UnusedIdempotencyStore());

        // Act
        var missingKey = await idempotency.Execute(withoutKey, DocumentCommandTestData.OperationOf(withoutKey), DocumentCommandTestData.RefuseToGenerate, TestContext.Current.CancellationToken);
        var missingContext = await idempotency.Execute(
            withoutContext, DocumentCommandTestData.OperationOf(withoutContext), DocumentCommandTestData.RefuseToGenerate, TestContext.Current.CancellationToken);

        // Assert
        missingKey.ShouldBeInvalid("Idempotency-Key");
        missingContext.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void DigestKey_hides_the_caller_key_behind_a_stable_valid_key()
    {
        // Arrange
        var callerKey = IdempotencyKey.From("customer.jane-doe:2026");

        // Act
        var digest = DocumentCommandIdempotency.DigestKey(callerKey);
        var repeatedDigest = DocumentCommandIdempotency.DigestKey(callerKey);
        var otherDigest = DocumentCommandIdempotency.DigestKey(IdempotencyKey.From("customer.jane-doe:2027"));

        // Assert
        digest.ShouldBe(repeatedDigest);
        digest.ShouldNotBe(otherDigest);
        digest.Value.Length.ShouldBe(64);
        digest.Value.ShouldNotBe(callerKey.Value);
    }

    [Fact]
    public void Replay_window_is_thirty_days()
    {
        // Act
        var window = DocumentCommandIdempotency.ReplayWindow;

        // Assert
        window.ShouldBe(TimeSpan.FromDays(30));
    }

    [Fact]
    public void Commands_select_the_current_template_and_preserve_resource_operation_scopes()
    {
        // Arrange
        var bookingId = Guid.CreateVersion7();
        var documentId = Guid.CreateVersion7();
        var auditContext = DocumentAuditTestData.CreateContext();

        // Act
        var generate = new GenerateContractDraftCommand(bookingId, auditContext, IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));
        var regenerate = new RegenerateDocumentDraftCommand(documentId, auditContext, IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));
        var fingerprint = DocumentCommandIdempotency.CreateRequestFingerprint(generate.TemplateId, generate.TemplateVersion);

        // Assert
        generate.TemplateId.ShouldBe(DocumentTemplates.TourServiceContractId);
        generate.TemplateVersion.ShouldBe(DocumentTemplates.TourServiceContractVersion);
        regenerate.TemplateId.ShouldBe(generate.TemplateId);
        regenerate.TemplateVersion.ShouldBe(generate.TemplateVersion);
        generate.Scope.Value.ShouldBe($"admin.documents.generate-contract-draft:{bookingId:N}");
        regenerate.Scope.Value.ShouldBe($"admin.documents.regenerate-draft:{documentId:N}");
        fingerprint.ShouldBe(RequestFingerprint);
    }
}
