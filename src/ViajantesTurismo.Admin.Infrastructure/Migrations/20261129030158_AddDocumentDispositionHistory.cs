using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ViajantesTurismo.Admin.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261129030158_AddDocumentDispositionHistory : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "disposition_history");

        migrationBuilder.CreateTable(
            name: "entries",
            schema: "disposition_history",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                TargetId = table.Column<Guid>(type: "uuid", nullable: false),
                DocumentLineageId = table.Column<Guid>(type: "uuid", nullable: true),
                OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                HoldBasis = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: true),
                PurposeCode = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                AuthorityReference = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ActorId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ReasonCode = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                EffectiveFrom = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ReviewDueAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_entries", x => x.Id);
                table.CheckConstraint("CK_entries_HoldChangeAttributed", "\"Kind\" NOT IN ('HoldPlaced', 'HoldReleased') OR (\"DocumentLineageId\" IS NOT NULL AND \"ActorId\" IS NOT NULL\n    AND (\"Kind\" <> 'HoldReleased' OR \"ReasonCode\" IS NOT NULL))");
                table.CheckConstraint("CK_entries_HoldPlacementComplete", "\"Kind\" <> 'HoldPlaced' OR (\"HoldBasis\" IS NOT NULL AND \"PurposeCode\" IS NOT NULL AND \"AuthorityReference\" IS NOT NULL\n    AND \"EffectiveFrom\" IS NOT NULL AND \"ReviewDueAt\" IS NOT NULL)");
            });

        migrationBuilder.CreateTable(
            name: "watermarks",
            schema: "disposition_history",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CompleteThrough = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RecordedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_watermarks", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_entries_OccurredAt",
            schema: "disposition_history",
            table: "entries",
            column: "OccurredAt");

        migrationBuilder.CreateIndex(
            name: "IX_watermarks_CompleteThrough",
            schema: "disposition_history",
            table: "watermarks",
            column: "CompleteThrough");

        // EF cannot model triggers. They make both history tables append-only for every role, including the owner.
        migrationBuilder.Sql(
            """
            CREATE FUNCTION disposition_history.reject_history_mutation()
            RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION USING ERRCODE = '23514', MESSAGE = 'Document disposition history is append-only.';
            END;
            $$;

            CREATE TRIGGER "TR_entries_AppendOnly" BEFORE UPDATE OR DELETE ON disposition_history.entries
                FOR EACH ROW EXECUTE FUNCTION disposition_history.reject_history_mutation();
            CREATE TRIGGER "TR_entries_RejectTruncate" BEFORE TRUNCATE ON disposition_history.entries
                FOR EACH STATEMENT EXECUTE FUNCTION disposition_history.reject_history_mutation();
            CREATE TRIGGER "TR_watermarks_AppendOnly" BEFORE UPDATE OR DELETE ON disposition_history.watermarks
                FOR EACH ROW EXECUTE FUNCTION disposition_history.reject_history_mutation();
            CREATE TRIGGER "TR_watermarks_RejectTruncate" BEFORE TRUNCATE ON disposition_history.watermarks
                FOR EACH STATEMENT EXECUTE FUNCTION disposition_history.reject_history_mutation();
            """);
    }

    /// <inheritdoc />
    /// <remarks>A rollback must never erase recorded disposition history, which restore suppression depends on.</remarks>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DO $$ BEGIN
                IF EXISTS (SELECT 1 FROM disposition_history.entries) OR EXISTS (SELECT 1 FROM disposition_history.watermarks) THEN
                    RAISE EXCEPTION 'Document disposition history exists. Use an approved forward recovery or restore procedure.';
                END IF;
            END $$;
            """);

        // Dropping the tables drops their triggers; the function and the schema that Up created are removed explicitly.
        migrationBuilder.DropTable(
            name: "entries",
            schema: "disposition_history");

        migrationBuilder.DropTable(
            name: "watermarks",
            schema: "disposition_history");

        migrationBuilder.Sql("DROP FUNCTION disposition_history.reject_history_mutation();");

        migrationBuilder.DropSchema(
            name: "disposition_history");
    }
}
