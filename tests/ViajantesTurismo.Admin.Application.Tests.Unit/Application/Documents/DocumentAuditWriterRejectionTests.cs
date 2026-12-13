using SharedKernel.DispositionHold;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentAuditWriterRejectionTests
{
    [Fact]
    public async Task AddRejected_persists_the_rejection_with_the_resources_captured_by_the_command()
    {
        // Arrange
        var occurredAt = new DateTimeOffset(2026, 7, 18, 10, 30, 0, TimeSpan.Zero);
        var auditStore = new FakeDocumentAuditStore();
        var unitOfWork = new FakeUnitOfWork();
        var writer = new DocumentAuditWriter(auditStore, unitOfWork, new FakeTimeProvider(occurredAt));
        var auditContext = DocumentAuditTestData.CreateContext();
        var rejection = new DocumentRejectionAudit(
            DocumentAuditReasonCode.StateConflict,
            DocumentId: Guid.CreateVersion7(),
            DocumentLineageId: Guid.CreateVersion7(),
            HoldBasis: nameof(HoldBasis.LegalClaim),
            HoldId: Guid.CreateVersion7());

        // Act
        var result = await writer.AddRejected(
            auditContext, DocumentAuditOperation.ReleaseHold, rejection, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var record = auditStore.Records.ShouldHaveSingleItem();
        record.Outcome.ShouldBe(DocumentAuditOutcome.Rejected);
        record.Operation.ShouldBe(DocumentAuditOperation.ReleaseHold);
        record.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        record.ActorId.ShouldBe(auditContext.ActorId);
        record.DocumentId.ShouldBe(rejection.DocumentId);
        record.HoldId.ShouldBe(rejection.HoldId);
        record.HoldBasis.ShouldBe(nameof(HoldBasis.LegalClaim));
        record.OccurredAtUtc.ShouldBe(occurredAt.UtcDateTime);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }
}
