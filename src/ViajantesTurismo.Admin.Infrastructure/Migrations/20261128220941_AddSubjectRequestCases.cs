using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ViajantesTurismo.Admin.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261128220941_AddSubjectRequestCases : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "privacy");

        migrationBuilder.CreateTable(
            name: "subject_request_audit",
            schema: "privacy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CaseId = table.Column<Guid>(type: "uuid", nullable: false),
                Action = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ActorId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ActiveStaffCount = table.Column<int>(type: "integer", nullable: true),
                VerificationMethod = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                RefusalReason = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                ErasedRecordCount = table.Column<int>(type: "integer", nullable: true),
                RetainedRecordCount = table.Column<int>(type: "integer", nullable: true),
                OccurredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_subject_request_audit", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "subject_requests",
            schema: "privacy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                SubjectCustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                CaseReference = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                OpenedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                OpenedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                VerificationMethod = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                VerificationReference = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                VerifiedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                VerifiedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ExportDeliveryCount = table.Column<int>(type: "integer", nullable: false),
                LastExportedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ErasureRequestedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ErasureRequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ErasureRequestActiveStaffCount = table.Column<int>(type: "integer", nullable: true),
                ErasureApprovedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ErasureApprovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ErasureApprovalActiveStaffCount = table.Column<int>(type: "integer", nullable: true),
                RefusalReason = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                ErasedDraftRevisionCount = table.Column<int>(type: "integer", nullable: true),
                RetainedFinalizedRevisionCount = table.Column<int>(type: "integer", nullable: true),
                RejectionReasonCode = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ClosedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_subject_requests", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_subject_request_audit_CaseId_OccurredAtUtc",
            schema: "privacy",
            table: "subject_request_audit",
            columns: new[] { "CaseId", "OccurredAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_subject_requests_OpenedAt",
            schema: "privacy",
            table: "subject_requests",
            column: "OpenedAt");

        migrationBuilder.CreateIndex(
            name: "IX_subject_requests_SubjectCustomerId",
            schema: "privacy",
            table: "subject_requests",
            column: "SubjectCustomerId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "subject_request_audit",
            schema: "privacy");

        migrationBuilder.DropTable(
            name: "subject_requests",
            schema: "privacy");

        migrationBuilder.DropSchema(
            name: "privacy");
    }
}
