using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ViajantesTurismo.Admin.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261128182002_AddDocumentHoldReleaseRequests : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "release_requests",
            schema: "disposition_hold",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                HoldId = table.Column<Guid>(type: "uuid", nullable: false),
                DocumentLineageId = table.Column<Guid>(type: "uuid", nullable: false),
                ProposedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ReasonCode = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ProposedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RequestActiveStaffCount = table.Column<int>(type: "integer", nullable: false),
                ApprovedBy = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ApprovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ApprovalActiveStaffCount = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_release_requests", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_release_requests_DocumentLineageId",
            schema: "disposition_hold",
            table: "release_requests",
            column: "DocumentLineageId");

        migrationBuilder.CreateIndex(
            name: "IX_release_requests_HoldId_Pending",
            schema: "disposition_hold",
            table: "release_requests",
            column: "HoldId",
            unique: true,
            filter: "\"ApprovedAt\" IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "release_requests",
            schema: "disposition_hold");
    }
}
