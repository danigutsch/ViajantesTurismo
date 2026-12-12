using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Records that a draft or idempotency purge removed nothing because the hold state was unknown.</summary>
/// <param name="Kind">The purge that was refused.</param>
public sealed record RecordRefusedDocumentPurgeCommand(DocumentRetentionPurgeKind Kind) : ICommand<Result>;
