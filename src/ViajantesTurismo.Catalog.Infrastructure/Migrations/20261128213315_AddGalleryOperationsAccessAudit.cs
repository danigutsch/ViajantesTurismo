using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ViajantesTurismo.Catalog.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261128213315_AddGalleryOperationsAccessAudit : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "operations");

        migrationBuilder.CreateTable(
            name: "gallery_access_audit",
            schema: "operations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Access = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                ActorId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                CatalogTourId = table.Column<Guid>(type: "uuid", nullable: true),
                Sequence = table.Column<long>(type: "bigint", nullable: true),
                WorkflowCorrelationId = table.Column<Guid>(type: "uuid", nullable: true),
                Found = table.Column<bool>(type: "boolean", nullable: false),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_gallery_access_audit", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_gallery_access_audit_WorkflowCorrelationId_OccurredAtUtc",
            schema: "operations",
            table: "gallery_access_audit",
            columns: new[] { "WorkflowCorrelationId", "OccurredAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "gallery_access_audit",
            schema: "operations");

        migrationBuilder.DropSchema(
            name: "operations");
    }
}
