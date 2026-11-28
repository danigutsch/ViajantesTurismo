using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ViajantesTurismo.Catalog.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261129003212_AddCatalogPhotoCredits : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PhotoCreditAuditRecords",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ImageId = table.Column<Guid>(type: "uuid", nullable: false),
                Operation = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ActorId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PhotoCreditAuditRecords", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PhotoCredits",
            columns: table => new
            {
                ImageId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatorName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                CreatorKind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                WorkTitle = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                SourceUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                License = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                LicenseTermsUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PhotoCredits", x => x.ImageId);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PhotoCreditAuditRecords_ImageId_OccurredAt_Id",
            table: "PhotoCreditAuditRecords",
            columns: new[] { "ImageId", "OccurredAt", "Id" });

        migrationBuilder.CreateIndex(
            name: "IX_PhotoCredits_Status",
            table: "PhotoCredits",
            column: "Status");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PhotoCreditAuditRecords");

        migrationBuilder.DropTable(
            name: "PhotoCredits");
    }
}
