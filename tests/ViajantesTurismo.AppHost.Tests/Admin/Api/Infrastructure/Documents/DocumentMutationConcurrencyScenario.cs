using Npgsql;

namespace ViajantesTurismo.AppHost.Tests.Admin.Api.Infrastructure.Documents;

/// <summary>Installs a trigger that suppresses updates to one document lineage, simulating a concurrent mutation, and removes it on dispose.</summary>
internal sealed class DocumentMutationConcurrencyScenario : IAsyncDisposable
{
    private readonly NpgsqlDataSource dataSource;
    private readonly Guid documentId;
    private readonly Guid lineageId;
    private readonly string triggerName;
    private readonly string functionName;

    private DocumentMutationConcurrencyScenario(NpgsqlDataSource dataSource, Guid documentId, Guid lineageId)
    {
        this.dataSource = dataSource;
        this.documentId = documentId;
        this.lineageId = lineageId;
        var suffix = Guid.CreateVersion7().ToString("N");
        triggerName = $"document_mutation_concurrency_trigger_{suffix}";
        functionName = $"document_mutation_concurrency_function_{suffix}";
    }

    /// <summary>Resolves the lineage of <paramref name="documentId"/> and installs the suppressing trigger.</summary>
    public static async Task<DocumentMutationConcurrencyScenario> Create(
        string connectionString,
        Guid documentId,
        CancellationToken ct)
    {
        Guid lineageId;
        await using (var lookupConnection = new NpgsqlConnection(connectionString))
        {
            await lookupConnection.OpenAsync(ct);
            await using var command = new NpgsqlCommand(
                "SELECT \"LineageId\" FROM document_workflow.revisions WHERE \"Id\" = @documentId;");
            command.Connection = lookupConnection;
            command.Parameters.AddWithValue("documentId", documentId);
            var lineageIdValue = await command.ExecuteScalarAsync(ct);
            if (lineageIdValue is not Guid resolvedLineageId)
            {
                throw new InvalidOperationException("The document mutation scenario requires an existing document lineage.");
            }

            lineageId = resolvedLineageId;
        }

        var dataSource = NpgsqlDataSource.Create(connectionString);
        var scenario = new DocumentMutationConcurrencyScenario(dataSource, documentId, lineageId);
        try
        {
            await scenario.Install(ct);
            return scenario;
        }
        catch
        {
            await scenario.DisposeAsync();
            throw;
        }
    }

    /// <summary>Reads the document audit records for the scenario's document.</summary>
    public async Task<IReadOnlyList<DocumentAuditEntry>> GetDocumentAuditMetadata(CancellationToken ct) =>
        await DocumentAuditMetadataReader.ReadByDocumentId(dataSource, documentId, ct);

    /// <summary>Drops the trigger and function and disposes the data source.</summary>
    public async ValueTask DisposeAsync()
    {
        await using var command = dataSource.CreateCommand(
            $"""
            DROP TRIGGER IF EXISTS "{triggerName}" ON document_workflow.lineages;
            DROP FUNCTION IF EXISTS "{functionName}"();
            """);
        _ = await command.ExecuteNonQueryAsync(CancellationToken.None);
        await dataSource.DisposeAsync();
    }

    private async Task Install(CancellationToken ct)
    {
        await using var command = dataSource.CreateCommand(
            $"""
            CREATE FUNCTION "{functionName}"()
            RETURNS trigger
            LANGUAGE plpgsql
            AS $$
            BEGIN
                IF NEW."Id" = '{lineageId:D}'::uuid THEN
                    RETURN NULL;
                END IF;

                RETURN NEW;
            END;
            $$;

            CREATE TRIGGER "{triggerName}"
            BEFORE UPDATE ON document_workflow.lineages
            FOR EACH ROW
            EXECUTE FUNCTION "{functionName}"();
            """);
        _ = await command.ExecuteNonQueryAsync(ct);
    }
}
