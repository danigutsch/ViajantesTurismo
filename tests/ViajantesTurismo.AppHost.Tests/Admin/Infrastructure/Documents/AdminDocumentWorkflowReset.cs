using Npgsql;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>Empties the document workflow tables, which live in their own schema and so outlive a reset of the public schema.</summary>
internal static class AdminDocumentWorkflowReset
{
    /// <summary>Removes every lineage and revision. The travel documents that reference them must already be gone.</summary>
    /// <param name="connection">An open connection to the Admin database.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    public static async Task Reset(NpgsqlConnection connection, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("DELETE FROM document_workflow.lineages", connection);
        _ = await command.ExecuteNonQueryAsync(ct);
    }
}
