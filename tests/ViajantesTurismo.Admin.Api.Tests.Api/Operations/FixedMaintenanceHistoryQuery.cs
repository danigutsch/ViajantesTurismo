using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Operations;

/// <summary>Maintenance history query that always answers with the given history and counts its reads.</summary>
internal sealed class FixedMaintenanceHistoryQuery(DocumentMaintenanceHistoryDto history) : IDocumentMaintenanceHistoryQuery
{
    /// <summary>Gets how many times the history was read.</summary>
    public int Reads
    {
        get; private set;
    }

    /// <inheritdoc />
    public Task<DocumentMaintenanceHistoryDto> Read(CancellationToken ct)
    {
        Reads++;
        return Task.FromResult(history);
    }
}
