using ViajantesTurismo.Admin.Application.Documents.Maintenance;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>Builds schedule control commands for the document maintenance tests.</summary>
internal static class DocumentMaintenanceControlCommands
{
    /// <summary>Creates a confirmed pause of the draft retention schedule under a new request identifier.</summary>
    public static ControlDocumentMaintenanceCommand OperatorPause() =>
        new(DocumentMaintenanceJob.Drafts, DocumentMaintenanceControlAction.Pause,
            new CreateDocumentMaintenanceControlDto
            {
                RequestId = Guid.CreateVersion7(),
                Confirmed = true,
                Reason = "Synthetic operator pause."
            },
            "test-scheduler-actor");
}
