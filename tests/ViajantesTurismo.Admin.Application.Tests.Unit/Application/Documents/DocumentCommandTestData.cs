using SharedKernel.Idempotency;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Creates idempotent document commands without running their handlers.</summary>
internal static class DocumentCommandTestData
{
    /// <summary>Creates a contract command with a new operation key.</summary>
    public static GenerateContractDraftCommand CreateCommand() => new(
        Guid.CreateVersion7(), DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

    /// <summary>Describes the operation the command claims.</summary>
    public static DocumentCommandOperation OperationOf(GenerateContractDraftCommand command, Guid? lineageId = null) => new(
        command.Scope,
        command.IdempotencyKey,
        command.TemplateId,
        command.TemplateVersion,
        lineageId,
        new DocumentRejectionAudit(DocumentAuditReasonCode.StateConflict, BookingId: command.BookingId));

    /// <summary>Fails the test when a document is generated although the operation must not run.</summary>
    public static ValueTask<Result<Guid>> RefuseToGenerate(CancellationToken ct) =>
        throw new InvalidOperationException("The document must not be generated.");
}
