using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentAuditWriterTests
{
    [Fact]
    public async Task Add_rejects_a_missing_audit_context()
    {
        // Arrange
        var scenario = DocumentAuditWriterScenario.Create();

        // Act
        var result = await scenario.Writer.Add(
            null!,
            DocumentAuditOperation.Finalize,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            1,
            DocumentAuditOutcome.Succeeded,
            DocumentAuditReasonCode.ManualFinalize,
            TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.AuditStore.Records.ShouldBeEmpty();
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Add_persists_valid_metadata_in_the_current_unit_of_work()
    {
        // Arrange
        var occurredAt = new DateTimeOffset(2026, 7, 18, 10, 30, 0, TimeSpan.Zero);
        var scenario = DocumentAuditWriterScenario.At(occurredAt);
        var auditContext = DocumentAuditTestData.CreateContext();
        var documentId = Guid.CreateVersion7();
        var bookingId = Guid.CreateVersion7();

        // Act
        var result = await scenario.Writer.Add(
            auditContext,
            DocumentAuditOperation.Read,
            documentId,
            bookingId,
            3,
            DocumentAuditOutcome.Succeeded,
            DocumentAuditReasonCode.None,
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var record = scenario.AuditStore.Records.ShouldHaveSingleItem();
        record.ActorId.ShouldBe(auditContext.ActorId);
        record.CorrelationId.ShouldBe(auditContext.CorrelationId);
        record.DocumentId.ShouldBe(documentId);
        record.BookingId.ShouldBe(bookingId);
        record.DocumentRevision.ShouldBe(3);
        record.OccurredAtUtc.ShouldBe(occurredAt.UtcDateTime);
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Add_records_a_not_found_rejection_without_the_unresolved_document_ID()
    {
        // Arrange
        var scenario = DocumentAuditWriterScenario.Create();

        // Act
        var result = await scenario.Writer.Add(
            DocumentAuditTestData.CreateContext(),
            DocumentAuditOperation.Approve,
            Guid.CreateVersion7(),
            null,
            null,
            DocumentAuditOutcome.Rejected,
            DocumentAuditReasonCode.DocumentNotFound,
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var record = scenario.AuditStore.Records.ShouldHaveSingleItem();
        record.DocumentId.ShouldBeNull();
        record.ReasonCode.ShouldBe(DocumentAuditReasonCode.DocumentNotFound);
    }

    [Fact]
    public async Task AddHold_records_a_not_found_rejection_without_the_unresolved_document_ID()
    {
        // Arrange
        var scenario = DocumentAuditWriterScenario.Create();

        // Act
        var result = await scenario.Writer.AddHold(
            DocumentAuditTestData.CreateContext(),
            DocumentAuditOperation.PlaceHold,
            Guid.CreateVersion7(),
            null,
            null,
            DocumentAuditOutcome.Rejected,
            DocumentAuditReasonCode.DocumentNotFound,
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.AuditStore.Records.ShouldHaveSingleItem().DocumentId.ShouldBeNull();
    }

    [Fact]
    public async Task Add_does_not_persist_invalid_record_metadata()
    {
        // Arrange
        var scenario = DocumentAuditWriterScenario.Create();

        // Act
        var result = await scenario.Writer.Add(
            DocumentAuditTestData.CreateContext(),
            DocumentAuditOperation.Read,
            Guid.Empty,
            Guid.CreateVersion7(),
            1,
            DocumentAuditOutcome.Succeeded,
            DocumentAuditReasonCode.None,
            TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.AuditStore.Records.ShouldBeEmpty();
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
