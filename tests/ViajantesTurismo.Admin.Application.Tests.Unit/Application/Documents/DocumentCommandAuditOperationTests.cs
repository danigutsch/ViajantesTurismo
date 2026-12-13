using SharedKernel.Mediator.Transactions;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentCommandAuditOperationTests
{
    [Theory]
    [MemberData(nameof(DocumentCommandAuditOperationExamples.All), MemberType = typeof(DocumentCommandAuditOperationExamples))]
    public void Document_command_names_its_own_operation_in_audit_evidence(
        Func<DocumentAuditOperation> readOperation,
        DocumentAuditOperation expected)
    {
        // Arrange
        ArgumentNullException.ThrowIfNull(readOperation);

        // Act
        var operation = readOperation();

        // Assert
        operation.ShouldBe(expected);
    }

    [Fact]
    public void Restore_replay_runs_one_at_a_time_and_keeps_the_export_out_of_its_text()
    {
        // Arrange
        var command = DocumentCommandAuditOperationExamples.Replay();

        // Act
        var locks = ((ITransactionLockDeclaration)command).TransactionLocks;
        var text = command.ToString();

        // Assert
        locks.ShouldHaveSingleItem().ShouldBe("admin:document-disposition-history-replay");
        text.ShouldBe("ReplayDocumentDispositionHistoryExportCommand [redacted]");
    }
}
