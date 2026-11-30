using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ViajantesTurismo.Admin.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261130014204_AddDocumentHoldReleaseRequestHistory : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "ActiveStaffCount",
            schema: "disposition_history",
            table: "entries",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "ReleaseRequestId",
            schema: "disposition_history",
            table: "entries",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_entries_HoldReleaseRequestNamed",
            schema: "disposition_history",
            table: "entries",
            sql: "\"Kind\" NOT IN ('HoldReleaseProposed', 'HoldReleaseWithdrawn') OR (\"DocumentLineageId\" IS NOT NULL AND \"ActorId\" IS NOT NULL AND \"ReleaseRequestId\" IS NOT NULL AND (\"Kind\" <> 'HoldReleaseProposed' OR (\"ReasonCode\" IS NOT NULL AND \"ActiveStaffCount\" IS NOT NULL)))");
    }

    /// <inheritdoc />
    /// <remarks>
    /// A rollback must not drop the request and the staff count of recorded hold release entries, which a restore replay
    /// needs and which the append-only history cannot record again. EF cannot scaffold this data-safety precondition. The
    /// migration creates no schema, so the rollback drops none.
    /// </remarks>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DO $$ BEGIN
                IF EXISTS (SELECT 1 FROM disposition_history.entries WHERE "ReleaseRequestId" IS NOT NULL OR "ActiveStaffCount" IS NOT NULL) THEN
                    RAISE EXCEPTION 'Document hold release request history exists. Use an approved forward recovery or restore procedure.';
                END IF;
            END $$;
            """);

        migrationBuilder.DropCheckConstraint(
            name: "CK_entries_HoldReleaseRequestNamed",
            schema: "disposition_history",
            table: "entries");

        migrationBuilder.DropColumn(
            name: "ActiveStaffCount",
            schema: "disposition_history",
            table: "entries");

        migrationBuilder.DropColumn(
            name: "ReleaseRequestId",
            schema: "disposition_history",
            table: "entries");
    }
}
