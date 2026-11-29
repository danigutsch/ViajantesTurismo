using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ViajantesTurismo.Admin.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261129045727_AddDocumentIdempotencyPurgeHistory : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "IdempotencyKey",
            schema: "disposition_history",
            table: "entries",
            type: "character varying(255)",
            maxLength: 255,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "IdempotencyScope",
            schema: "disposition_history",
            table: "entries",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_entries_IdempotencyPurgeNamed",
            schema: "disposition_history",
            table: "entries",
            sql: "\"Kind\" <> 'IdempotencyEntryPurged' OR (\"IdempotencyScope\" IS NOT NULL AND \"IdempotencyKey\" IS NOT NULL)");
    }

    /// <inheritdoc />
    /// <remarks>
    /// A rollback must not drop the scope and key of recorded idempotency purges, which a restore replay needs and which
    /// the append-only history cannot record again. EF cannot scaffold this data-safety precondition. The migration
    /// creates no schema, so the rollback drops none.
    /// </remarks>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DO $$ BEGIN
                IF EXISTS (SELECT 1 FROM disposition_history.entries WHERE "Kind" = 'IdempotencyEntryPurged') THEN
                    RAISE EXCEPTION 'Document idempotency purge history exists. Use an approved forward recovery or restore procedure.';
                END IF;
            END $$;
            """);

        migrationBuilder.DropCheckConstraint(
            name: "CK_entries_IdempotencyPurgeNamed",
            schema: "disposition_history",
            table: "entries");

        migrationBuilder.DropColumn(
            name: "IdempotencyKey",
            schema: "disposition_history",
            table: "entries");

        migrationBuilder.DropColumn(
            name: "IdempotencyScope",
            schema: "disposition_history",
            table: "entries");
    }
}
