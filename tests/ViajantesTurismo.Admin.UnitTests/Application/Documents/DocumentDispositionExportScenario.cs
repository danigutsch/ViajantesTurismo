using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.UnitTests.Documents;

namespace ViajantesTurismo.Admin.UnitTests.Application.Documents;

/// <summary>
/// Composes the export handler over an in-memory source history and the replay handler over an in-memory restored
/// history, a recording replay target and a shared audit store, at a fixed instant.
/// </summary>
internal sealed class DocumentDispositionExportScenario
{
    private readonly ExportDocumentDispositionHistoryCommandHandler export;
    private readonly ReplayDocumentDispositionHistoryExportCommandHandler replay;

    /// <summary>Creates the scenario with a clock fixed at <paramref name="now" />.</summary>
    public DocumentDispositionExportScenario(DateTimeOffset now)
    {
        var writer = new DocumentAuditWriter(Audits, new FakeUnitOfWork(), new FakeTimeProvider(now));
        export = new ExportDocumentDispositionHistoryCommandHandler(Source, writer, new FakeTimeProvider(now));
        replay = new ReplayDocumentDispositionHistoryExportCommandHandler(Restored, Target, writer);
    }

    /// <summary>Gets the history of the database of record.</summary>
    public FakeDocumentDispositionHistoryStore Source { get; } = new();

    /// <summary>Gets the history of the restored database.</summary>
    public FakeDocumentDispositionHistoryStore Restored { get; } = new();

    /// <summary>Gets the replay operations the restored database received.</summary>
    public RecordingDocumentReplayTarget Target { get; } = new();

    /// <summary>Gets the audit records both handlers wrote.</summary>
    public FakeDocumentAuditStore Audits { get; } = new();

    /// <summary>Exports the source history from <paramref name="since" /> as a synthetic actor.</summary>
    public ValueTask<Result<DocumentDispositionHistoryExportDto>> Export(DateTimeOffset? since, CancellationToken ct) =>
        export.Handle(new ExportDocumentDispositionHistoryCommand(since, DocumentAuditTestData.CreateContext()), ct);

    /// <summary>Sends the given export command.</summary>
    public ValueTask<Result<DocumentDispositionHistoryExportDto>> Send(ExportDocumentDispositionHistoryCommand command, CancellationToken ct) =>
        export.Handle(command, ct);

    /// <summary>Replays a file into the restored history as a synthetic actor.</summary>
    public ValueTask<Result<GetDocumentDispositionReplayDto>> Replay(DateTimeOffset backupPoint, DocumentDispositionHistoryExportDto file, CancellationToken ct) =>
        replay.Handle(new ReplayDocumentDispositionHistoryExportCommand(backupPoint, file, DocumentAuditTestData.CreateContext()), ct);

    /// <summary>Sends the given replay command.</summary>
    public ValueTask<Result<GetDocumentDispositionReplayDto>> Send(ReplayDocumentDispositionHistoryExportCommand command, CancellationToken ct) =>
        replay.Handle(command, ct);
}
