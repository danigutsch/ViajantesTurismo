using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Requests that a restored Admin database replay the authoritative disposition history recorded after its backup.</summary>
/// <param name="BackupPoint">The backup's recovery point, taken from the backup's own metadata.</param>
/// <param name="Authoritative">The history read from the source of record, from at least the settling period before the backup point.</param>
public sealed record ReplayDocumentDispositionHistoryCommand(
    DateTimeOffset BackupPoint,
    DocumentDispositionHistorySnapshot Authoritative) : ICommand<Result<DocumentRestoreReplayReport>>;
