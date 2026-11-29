using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>
/// A deliberately faulty migration scaffolded like EF Core 11: <c>Up</c> ensures its schema and creates a table, and
/// <c>Down</c> drops the table but leaves the schema behind.
/// </summary>
internal sealed class SchemaLeavingMigration : Migration
{
    /// <summary>The schema that <c>Up</c> creates and <c>Down</c> leaves behind.</summary>
    internal const string Schema = "rehearsal_leftover";

    /// <summary>Applies <c>Up</c> to the database of <paramref name="context" />.</summary>
    internal Task ApplyUp(DbContext context, CancellationToken ct) => Apply(context, UpOperations, ct);

    /// <summary>Applies <c>Down</c> to the database of <paramref name="context" />.</summary>
    internal Task ApplyDown(DbContext context, CancellationToken ct) => Apply(context, DownOperations, ct);

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(Schema);
        migrationBuilder.CreateTable(
            name: "entries",
            schema: Schema,
            columns: table => new { Id = table.Column<Guid>(type: "uuid", nullable: false) },
            constraints: table => table.PrimaryKey("PK_entries", entry => entry.Id));
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable(name: "entries", schema: Schema);

    private Task Apply(DbContext context, IReadOnlyList<MigrationOperation> operations, CancellationToken ct)
    {
        ActiveProvider = context.Database.ProviderName;
        return Execute(context, operations, ct);
    }

    private static async Task Execute(DbContext context, IReadOnlyList<MigrationOperation> operations, CancellationToken ct)
    {
        foreach (var command in context.GetService<IMigrationsSqlGenerator>().Generate(operations))
        {
            _ = await context.Database.ExecuteSqlRawAsync(command.CommandText, ct);
        }
    }
}
