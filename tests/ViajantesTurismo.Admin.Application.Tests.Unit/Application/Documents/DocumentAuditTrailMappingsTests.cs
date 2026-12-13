using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentAuditTrailMappingsTests
{
    [Fact]
    public void Map_records_the_acknowledgement_with_its_actor_document_and_time()
    {
        // Arrange
        var domainEvent = new DocumentChangesAcknowledgedDomainEvent(
            "actor", "correlation", Guid.CreateVersion7(), Guid.CreateVersion7(), null, 2);
        var occurredAt = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

        // Act
        var record = DocumentAuditTrailMappings.Map(domainEvent, occurredAt);

        // Assert
        record.Operation.ShouldBe(DocumentAuditOperation.AcknowledgeChanges);
        record.Outcome.ShouldBe(DocumentAuditOutcome.Succeeded);
        record.ReasonCode.ShouldBe(DocumentAuditReasonCode.ManualAcknowledgement);
        record.ActorId.ShouldBe("actor");
        record.CorrelationId.ShouldBe("correlation");
        record.DocumentId.ShouldBe(domainEvent.DocumentId);
        record.BookingId.ShouldBe(domainEvent.BookingId);
        record.DocumentRevision.ShouldBe(2);
        record.OccurredAtUtc.ShouldBe(occurredAt.UtcDateTime);
    }

    [Fact]
    public void Map_rejects_a_missing_acknowledgement()
    {
        // Arrange
        Func<object?> map = () => DocumentAuditTrailMappings.Map(null!, TimeProvider.System.GetUtcNow());

        // Act
        var exception = map.ShouldThrow<ArgumentNullException>();

        // Assert
        exception.ParamName.ShouldBe("domainEvent");
    }

    [Fact]
    public void Map_rejects_an_acknowledgement_whose_metadata_cannot_form_an_audit_record()
    {
        // Arrange
        var domainEvent = new DocumentChangesAcknowledgedDomainEvent(
            string.Empty, "correlation", Guid.CreateVersion7(), Guid.CreateVersion7(), null, 1);
        Func<object?> map = () => DocumentAuditTrailMappings.Map(domainEvent, TimeProvider.System.GetUtcNow());

        // Act
        var exception = map.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("An acknowledgement of document changes produced invalid audit metadata.");
    }
}
