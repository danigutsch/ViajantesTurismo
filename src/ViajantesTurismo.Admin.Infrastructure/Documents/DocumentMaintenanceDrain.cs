using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SharedKernel.BuildingBlocks;
using SharedKernel.DispositionHold;
using SharedKernel.Mediator;
using SharedKernel.Results;
using SharedKernel.Scheduling.Npgsql;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>Drains application-owned document retention batches within one scheduled execution.</summary>
internal sealed class DocumentMaintenanceDrain(
    IServiceScopeFactory scopeFactory,
    DocumentOperationTelemetry telemetry,
    ILogger<DocumentMaintenanceDrain> logger) : ILeasedJobBatch
{
    private const string AuditActor = "system:admin-document-audit-retention";

    private static readonly Dictionary<string, DocumentMaintenanceJob> JobsByName = DocumentMaintenanceSchedule.Jobs
        .ToDictionary(DocumentMaintenanceSchedule.GetJobName, StringComparer.Ordinal);

    /// <inheritdoc />
    public async ValueTask<int> Run(string jobName, CancellationToken ct) =>
        JobsByName.TryGetValue(jobName, out var job)
            ? await RunBatch(job, ct)
            : throw new ArgumentOutOfRangeException(nameof(jobName), "The job is not a document maintenance job.");

    /// <summary>Runs one retention batch and returns the number of removed entries.</summary>
    internal async ValueTask<int> RunBatch(DocumentMaintenanceJob job, CancellationToken ct)
    {
        var correlationId = Guid.CreateVersion7();
        return job switch
        {
            DocumentMaintenanceJob.Drafts =>
                await telemetry.Record(DocumentOperation.PurgeDrafts, correlationId, () => PurgeDrafts(ct), null, ct),
            DocumentMaintenanceJob.Audit =>
                await telemetry.Record(DocumentOperation.PurgeAudits, correlationId, () => PurgeAudit(correlationId, ct), null, ct),
            DocumentMaintenanceJob.Idempotency =>
                await telemetry.Record(DocumentOperation.PurgeIdempotency, correlationId, () => PurgeIdempotency(ct), null, ct),
            _ => throw new ArgumentOutOfRangeException(nameof(job), job, null),
        };
    }

    private async ValueTask<int> PurgeDrafts(CancellationToken ct)
    {
        var counts = await Purge(
            DocumentMaintenanceJob.Drafts,
            new PurgeExpiredDraftsCommand(),
            static failure => RefusalEvidence(DocumentRetentionPurgeKind.Drafts, failure),
            ct);
        return counts.Purged;
    }

    private async ValueTask<int> PurgeAudit(Guid correlationId, CancellationToken ct)
    {
        var audit = DocumentAuditContext.Create(AuditActor, correlationId.ToString("N")).Value;
        var counts = await Purge(
            DocumentMaintenanceJob.Audit,
            new PurgeExpiredDocumentAuditsCommand(audit),
            failure => AuditFailureEvidence(audit, failure, ct),
            ct);
        return counts.Purged;
    }

    private async ValueTask<int> PurgeIdempotency(CancellationToken ct)
    {
        var counts = await Purge(
            DocumentMaintenanceJob.Idempotency,
            new PurgeExpiredDocumentIdempotencyEntriesCommand(),
            static failure => RefusalEvidence(DocumentRetentionPurgeKind.IdempotencyEntries, failure),
            ct);
        if (counts.Unattributed > 0)
        {
            var jobName = DocumentMaintenanceSchedule.GetJobName(DocumentMaintenanceJob.Idempotency);
            DocumentRetentionLog.KeptUnattributed(logger, jobName, counts.Unattributed);
        }

        return counts.Purged;
    }

    /// <summary>
    /// Sends one purge. A failed purge has rolled back, so its evidence is stored by a second command, and the failure still fails the batch.
    /// </summary>
    private async ValueTask<DocumentPurgeCounts> Purge(
        DocumentMaintenanceJob job,
        ICommand<Result<DocumentPurgeCounts>> purge,
        Func<Exception, ICommand<Result>?> findFailureEvidence,
        CancellationToken ct)
    {
        try
        {
            var result = await Send(purge, ct);
            LogHeld(job, result.Value.Held);
            return result.Value;
        }
        catch (Exception failure) when (findFailureEvidence(failure) is { } evidence)
        {
            await RecordFailure(evidence, failure);
            throw;
        }
    }

    private async ValueTask RecordFailure(ICommand<Result> evidence, Exception purgeFailure)
    {
        try
        {
            _ = await Send(evidence, CancellationToken.None);
        }
        catch (Exception evidenceFailure)
        {
            throw new AggregateException(purgeFailure, evidenceFailure);
        }
    }

    private async ValueTask<TResponse> Send<TResponse>(ICommand<TResponse> command, CancellationToken ct)
        where TResponse : struct, IResultLike<TResponse>
    {
        using var scope = scopeFactory.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(command, ct);
        return result.ErrorDetails is { } error
            ? throw new InvalidOperationException($"The document retention command {command.GetType().Name} failed: {error.Code}.")
            : result;
    }

    private static RecordRefusedDocumentPurgeCommand? RefusalEvidence(DocumentRetentionPurgeKind kind, Exception failure) =>
        failure is DispositionHoldStateUnknownException ? new RecordRefusedDocumentPurgeCommand(kind) : null;

    private static RecordFailedDocumentAuditPurgeCommand? AuditFailureEvidence(
        DocumentAuditContext audit, Exception failure, CancellationToken ct) => failure switch
        {
            DispositionHoldStateUnknownException => new RecordFailedDocumentAuditPurgeCommand(audit, DocumentAuditOutcome.Refused),
            _ when failure.ShouldHandleAsFailure(ct) => new RecordFailedDocumentAuditPurgeCommand(audit, DocumentAuditOutcome.Rejected),
            _ => null,
        };

    private void LogHeld(DocumentMaintenanceJob job, int held)
    {
        if (held > 0)
        {
            var jobName = DocumentMaintenanceSchedule.GetJobName(job);
            DocumentRetentionLog.SkippedHeld(logger, jobName, held);
        }
    }
}
