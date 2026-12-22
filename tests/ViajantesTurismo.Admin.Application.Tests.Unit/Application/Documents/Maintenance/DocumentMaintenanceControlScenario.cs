using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents.Maintenance;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents.Maintenance;

/// <summary>The control handler over a recording store; the store accepts every control until a test gives it another outcome.</summary>
internal sealed class DocumentMaintenanceControlScenario
{
    /// <summary>Creates a scenario whose store answers every applied control with the outcome.</summary>
    /// <param name="storeOutcome">The outcome of the store, or <see langword="null" /> for success.</param>
    public DocumentMaintenanceControlScenario(Result? storeOutcome = null)
    {
        Store = new RecordingDocumentMaintenanceControlStore(storeOutcome ?? Result.Ok());
        Handler = new ControlDocumentMaintenanceCommandHandler(Store);
    }

    /// <summary>Gets the recording store.</summary>
    public RecordingDocumentMaintenanceControlStore Store
    {
        get;
    }

    /// <summary>Gets the handler over the store.</summary>
    public ControlDocumentMaintenanceCommandHandler Handler
    {
        get;
    }
}
