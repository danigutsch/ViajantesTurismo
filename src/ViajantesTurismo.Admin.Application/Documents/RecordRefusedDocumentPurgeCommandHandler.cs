using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Stores counts-only evidence of a refused draft or idempotency purge.</summary>
public sealed class RecordRefusedDocumentPurgeCommandHandler(
    IDocumentPurgeEvidenceStore evidenceStore,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<RecordRefusedDocumentPurgeCommand, Result>
{
    /// <summary>Stores evidence of a run that removed nothing.</summary>
    public async ValueTask<Result> Handle(RecordRefusedDocumentPurgeCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var evidence = DocumentRetentionPurgeRecord.Create(
            command.Kind, 0, 0, DocumentRetentionPurgeOutcome.Refused, timeProvider.GetUtcNow().UtcDateTime);
        if (evidence.IsFailure)
        {
            return evidence.ConvertError();
        }

        evidenceStore.Add(evidence.Value);
        await unitOfWork.SaveEntities(ct);
        return Result.Ok();
    }
}
