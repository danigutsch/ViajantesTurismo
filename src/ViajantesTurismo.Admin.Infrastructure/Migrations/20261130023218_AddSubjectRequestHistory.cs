using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ViajantesTurismo.Admin.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261130023218_AddSubjectRequestHistory : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "SubjectCustomerId",
            schema: "disposition_history",
            table: "entries",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SubjectRequestKind",
            schema: "disposition_history",
            table: "entries",
            type: "character varying(32)",
            maxLength: 32,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "VerificationMethod",
            schema: "disposition_history",
            table: "entries",
            type: "character varying(32)",
            maxLength: 32,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_entries_SubjectRequestNamed",
            schema: "disposition_history",
            table: "entries",
            sql: "\"Kind\" NOT IN ('SubjectRequestOpened', 'SubjectIdentityVerified', 'SubjectAccessExportDelivered', 'SubjectErasureRequested', 'SubjectErasureCompleted', 'SubjectErasureRefused', 'SubjectRequestRejected') OR (\"SubjectCustomerId\" IS NOT NULL AND \"SubjectRequestKind\" IS NOT NULL AND \"ActorId\" IS NOT NULL)");
    }

    /// <inheritdoc />
    /// <remarks>
    /// A rollback must not drop the subject, the right exercised and the verification method of recorded data-subject
    /// request changes, which a restore replay needs and which the append-only history cannot record again. EF cannot
    /// scaffold this data-safety precondition. The migration creates no schema, so the rollback drops none.
    /// </remarks>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DO $$ BEGIN
                IF EXISTS (SELECT 1 FROM disposition_history.entries
                    WHERE "SubjectCustomerId" IS NOT NULL OR "SubjectRequestKind" IS NOT NULL OR "VerificationMethod" IS NOT NULL) THEN
                    RAISE EXCEPTION 'Data-subject request history exists. Use an approved forward recovery or restore procedure.';
                END IF;
            END $$;
            """);

        migrationBuilder.DropCheckConstraint(
            name: "CK_entries_SubjectRequestNamed",
            schema: "disposition_history",
            table: "entries");

        migrationBuilder.DropColumn(
            name: "SubjectCustomerId",
            schema: "disposition_history",
            table: "entries");

        migrationBuilder.DropColumn(
            name: "SubjectRequestKind",
            schema: "disposition_history",
            table: "entries");

        migrationBuilder.DropColumn(
            name: "VerificationMethod",
            schema: "disposition_history",
            table: "entries");
    }
}
