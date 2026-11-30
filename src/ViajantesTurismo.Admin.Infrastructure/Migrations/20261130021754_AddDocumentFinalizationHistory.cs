using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ViajantesTurismo.Admin.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261130021754_AddDocumentFinalizationHistory : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ContentSha256",
            schema: "disposition_history",
            table: "entries",
            type: "character varying(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "RegenerationRequiredRevisionId",
            table: "DocumentLineages",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_entries_RevisionFinalizedNamed",
            schema: "disposition_history",
            table: "entries",
            sql: "\"Kind\" <> 'RevisionFinalized' OR (\"DocumentLineageId\" IS NOT NULL AND \"ContentSha256\" IS NOT NULL AND \"ReasonCode\" IS NOT NULL)");
    }

    /// <inheritdoc />
    /// <remarks>
    /// A rollback must not drop the digests of recorded finalizations, which a restore replay needs and which the
    /// append-only history cannot record again, nor the mark of a lineage that still has to be regenerated. EF cannot
    /// scaffold this data-safety precondition. The migration creates no schema, so the rollback drops none.
    /// </remarks>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DO $$ BEGIN
                IF EXISTS (SELECT 1 FROM disposition_history.entries WHERE "ContentSha256" IS NOT NULL)
                    OR EXISTS (SELECT 1 FROM public."DocumentLineages" WHERE "RegenerationRequiredRevisionId" IS NOT NULL) THEN
                    RAISE EXCEPTION 'Document finalization history exists. Use an approved forward recovery or restore procedure.';
                END IF;
            END $$;
            """);

        migrationBuilder.DropCheckConstraint(
            name: "CK_entries_RevisionFinalizedNamed",
            schema: "disposition_history",
            table: "entries");

        migrationBuilder.DropColumn(
            name: "ContentSha256",
            schema: "disposition_history",
            table: "entries");

        migrationBuilder.DropColumn(
            name: "RegenerationRequiredRevisionId",
            table: "DocumentLineages");
    }
}
