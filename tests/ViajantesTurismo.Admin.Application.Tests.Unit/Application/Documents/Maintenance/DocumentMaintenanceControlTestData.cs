using ViajantesTurismo.Admin.Application.Documents.Maintenance;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents.Maintenance;

/// <summary>Builds the maintenance control commands used by the control handler tests.</summary>
internal static class DocumentMaintenanceControlTestData
{
    /// <summary>The authenticated subject that issues the control.</summary>
    public const string ActorId = "admin-subject";

    /// <summary>The operation ID of the control request.</summary>
    public static readonly Guid RequestId = new("0198f2a0-0000-7000-8000-000000000001");

    /// <summary>The failed execution a retry names.</summary>
    public static readonly Guid FailedRunId = new("0198f2a0-0000-7000-8000-000000000002");

    /// <summary>Builds a confirmed request with a valid reason and the given failed execution.</summary>
    public static CreateDocumentMaintenanceControlDto ConfirmedInput(Guid? failedRunId = null) => new()
    {
        RequestId = RequestId,
        Confirmed = true,
        Reason = "Scheduled storage maintenance",
        FailedRunId = failedRunId,
    };

    /// <summary>Builds a control command for the audit maintenance job.</summary>
    public static ControlDocumentMaintenanceCommand Command(
        DocumentMaintenanceControlAction action,
        CreateDocumentMaintenanceControlDto input,
        string actorId = ActorId) =>
        new(DocumentMaintenanceJob.Audit, action, input, actorId);
}
