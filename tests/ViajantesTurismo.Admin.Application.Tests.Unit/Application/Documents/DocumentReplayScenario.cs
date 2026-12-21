using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>A restore with an empty disposition history and a replay target that applies every change, with the replay handler over them.</summary>
internal sealed class DocumentReplayScenario
{
    /// <summary>Gets the disposition history of the restore.</summary>
    public FakeDocumentDispositionHistoryStore Restored
    {
        get;
    } = new();

    /// <summary>Gets the target the replay applies the changes to.</summary>
    public RecordingDocumentReplayTarget Target
    {
        get;
    } = new();

    /// <summary>Gets the unit of work the replay saves through.</summary>
    public FakeUnitOfWork UnitOfWork
    {
        get;
    } = new();

    /// <summary>Creates a scenario with its replay handler.</summary>
    public DocumentReplayScenario() => Handler = new ReplayDocumentDispositionHistoryCommandHandler(Restored, Target, UnitOfWork);

    /// <summary>Gets the replay handler over the restore.</summary>
    public ReplayDocumentDispositionHistoryCommandHandler Handler
    {
        get;
    }
}
