using SharedKernel.Integrity;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>
/// Composes the export handler over an in-memory source history and the replay handler over an in-memory restored
/// history, a recording replay target and a shared audit store, at a fixed instant.
/// </summary>
internal sealed class DocumentDispositionExportScenario
{
    private readonly ExportDocumentDispositionHistoryCommandHandler export;
    private readonly ReplayDocumentDispositionHistoryExportCommandHandler replay;

    /// <summary>Creates the scenario with a clock fixed at <paramref name="now" /> and the test signing key.</summary>
    public DocumentDispositionExportScenario(DateTimeOffset now)
        : this(now, DocumentDispositionExportTestData.KeyRing)
    {
    }

    /// <summary>Creates the scenario with a clock fixed at <paramref name="now" /> and the given signing keys, or none.</summary>
    public DocumentDispositionExportScenario(DateTimeOffset now, HmacKeyRing? keyRing)
    {
        var writer = new DocumentAuditWriter(Audits, new FakeUnitOfWork(), new FakeTimeProvider(now));
        var signing = new DocumentDispositionHistorySigning(keyRing);
        export = new ExportDocumentDispositionHistoryCommandHandler(Source, writer, signing, new FakeTimeProvider(now));
        replay = new ReplayDocumentDispositionHistoryExportCommandHandler(Restored, Target, writer, signing);
    }

    /// <summary>Gets the history of the database of record.</summary>
    public FakeDocumentDispositionHistoryStore Source { get; } = new();

    /// <summary>Gets the history of the restored database.</summary>
    public FakeDocumentDispositionHistoryStore Restored { get; } = new();

    /// <summary>Gets the replay operations the restored database received.</summary>
    public RecordingDocumentReplayTarget Target { get; } = new();

    /// <summary>Gets the audit records both handlers wrote.</summary>
    public FakeDocumentAuditStore Audits { get; } = new();

    /// <summary>
    /// Adds to the source history the purge of an audit record one minute after the backup point and the watermark that
    /// completes the history one hour after it.
    /// </summary>
    public void AddAuditPurgeAndWatermark(Guid lineageId, DateTimeOffset backupPoint)
    {
        Source.Add(DocumentDispositionTestData.Removal(lineageId, backupPoint.AddMinutes(1)));
        Source.Add(DocumentDispositionTestData.Watermark(backupPoint.AddHours(1)));
    }

    /// <summary>Exports the source history from <paramref name="since" /> as a synthetic actor.</summary>
    public async ValueTask<Result<DocumentDispositionHistoryExportDto>> Export(DateTimeOffset? since, CancellationToken ct) =>
        await export.Handle(new ExportDocumentDispositionHistoryCommand(since, DocumentAuditTestData.CreateContext()), ct);

    /// <summary>Sends the given export command.</summary>
    public async ValueTask<Result<DocumentDispositionHistoryExportDto>> Send(ExportDocumentDispositionHistoryCommand command, CancellationToken ct) =>
        await export.Handle(command, ct);

    /// <summary>Replays a file into the restored history as a synthetic actor.</summary>
    public async ValueTask<Result<GetDocumentDispositionReplayDto>> Replay(DateTimeOffset backupPoint, DocumentDispositionHistoryExportDto file, CancellationToken ct) =>
        await replay.Handle(new ReplayDocumentDispositionHistoryExportCommand(backupPoint, file, DocumentAuditTestData.CreateContext()), ct);

    /// <summary>Sends the given replay command.</summary>
    public async ValueTask<Result<GetDocumentDispositionReplayDto>> Send(ReplayDocumentDispositionHistoryExportCommand command, CancellationToken ct) =>
        await replay.Handle(command, ct);
}
