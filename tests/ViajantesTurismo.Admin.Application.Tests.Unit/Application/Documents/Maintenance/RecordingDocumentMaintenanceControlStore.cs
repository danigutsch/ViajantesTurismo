using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents.Maintenance;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents.Maintenance;

/// <summary>Records each control that reaches the store and answers with a fixed outcome.</summary>
/// <param name="outcome">The result every applied control returns.</param>
internal sealed class RecordingDocumentMaintenanceControlStore(Result outcome) : IDocumentMaintenanceControlStore
{
    /// <summary>Gets the commands and trimmed reasons passed to <c>Apply</c>, in call order.</summary>
    public List<(ControlDocumentMaintenanceCommand Command, string Reason)> Applied { get; } = [];

    /// <inheritdoc />
    public ValueTask<Result> Apply(ControlDocumentMaintenanceCommand command, string reason, CancellationToken ct)
    {
        Applied.Add((command, reason));
        return ValueTask.FromResult(outcome);
    }
}
