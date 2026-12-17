using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SharedKernel.DocumentWorkflow.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>Places the sealed artifact bodies of the SharedKernel document workflow in the Admin table that holds them.</summary>
internal static class DocumentArtifactBodyStorage
{
    /// <summary>The schema of the table holding the sealed artifact payload for a revision.</summary>
    internal const string Schema = "public";

    /// <summary>The table holding the sealed artifact payload for a revision.</summary>
    internal const string TableName = "DocumentArtifactBodies";

    /// <summary>Maps the artifact bodies to the Admin table instead of the workflow's own.</summary>
    /// <param name="options">The storage options of the document workflow registration.</param>
    public static void Configure(DocumentWorkflowStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.ArtifactBodiesSchema = Schema;
        options.ArtifactBodiesTable = TableName;
    }

    /// <summary>
    /// Caps the stored body at the finalized artifact limit of the domain; the workflow's own rule only refuses an empty one.
    /// </summary>
    /// <param name="modelBuilder">The model, after the workflow has mapped its body table.</param>
    public static void LimitContentLength(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        var bodies = modelBuilder.Model.GetEntityTypes().FirstOrDefault(entity => entity.GetTableName() == TableName && entity.GetSchema() == Schema);
        if (bodies is not null)
        {
            modelBuilder.Entity(bodies.ClrType).ToTable(table => table.HasCheckConstraint(
                $"CK_{TableName}_MaxContentLength",
                string.Create(CultureInfo.InvariantCulture, $"octet_length(\"Content\") <= {DocumentLimits.MaxFinalizedArtifactBytes}")));
        }
    }
}
