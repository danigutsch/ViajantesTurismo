using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>What one disposition history replay did, entry by entry, before its changes are saved.</summary>
/// <param name="Report">The counts of the replay.</param>
/// <param name="Outcomes">The kind and outcome of each entry the replay applied, in replay order.</param>
/// <param name="RegenerationLineageIds">The distinct document lineages whose recorded finalization the restore could not reproduce.</param>
public sealed record DocumentRestoreReplayRun(
    DocumentRestoreReplayReport Report,
    IReadOnlyList<(DocumentDispositionKind Kind, DocumentReplayOutcome Outcome)> Outcomes,
    IReadOnlyList<Guid> RegenerationLineageIds);
