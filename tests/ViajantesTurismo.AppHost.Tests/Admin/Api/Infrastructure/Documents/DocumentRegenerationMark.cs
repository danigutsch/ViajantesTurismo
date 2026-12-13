using Npgsql;

namespace ViajantesTurismo.AppHost.Tests.Admin.Api.Infrastructure.Documents;

/// <summary>
/// Leaves a document lineage in the state the restore replay leaves it in when it cannot reproduce a recorded finalization:
/// the revision is marked, and it and every older revision can no longer be finalized.
/// </summary>
internal static class DocumentRegenerationMark
{
    /// <summary>Marks the lineage of <paramref name="revisionId" /> as requiring regeneration of that revision.</summary>
    /// <param name="connectionString">The Admin database of the API under test.</param>
    /// <param name="revisionId">The revision whose finalization the restore lost.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>How many lineages were marked.</returns>
    public static async Task<int> Apply(string connectionString, Guid revisionId, CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var command = dataSource.CreateCommand(
            """
            UPDATE document_workflow.lineages AS lineage
            SET "RegenerationRequiredRevisionId" = revision."Id",
                "HighestFinalizedRevision" = GREATEST(lineage."HighestFinalizedRevision", revision."Number"),
                "Version" = lineage."Version" + 1
            FROM document_workflow.revisions AS revision
            WHERE revision."Id" = @revisionId AND lineage."Id" = revision."LineageId";
            """);
        command.Parameters.AddWithValue("revisionId", revisionId);
        return await command.ExecuteNonQueryAsync(ct);
    }
}
