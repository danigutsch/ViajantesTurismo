using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ViajantesTurismo.Admin.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261128173242_AddStaffDirectory : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "staff");

        migrationBuilder.CreateTable(
            name: "directory_audit",
            schema: "staff",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                MemberId = table.Column<Guid>(type: "uuid", nullable: false),
                Change = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ActorId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ActiveStaffCount = table.Column<int>(type: "integer", nullable: false),
                OccurredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_directory_audit", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "members",
            schema: "staff",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SubjectId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                DisplayName = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                RegisteredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                DeactivatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_members", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_directory_audit_MemberId_OccurredAtUtc",
            schema: "staff",
            table: "directory_audit",
            columns: new[] { "MemberId", "OccurredAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_members_IsActive",
            schema: "staff",
            table: "members",
            column: "IsActive");

        migrationBuilder.CreateIndex(
            name: "IX_members_SubjectId",
            schema: "staff",
            table: "members",
            column: "SubjectId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "directory_audit",
            schema: "staff");

        migrationBuilder.DropTable(
            name: "members",
            schema: "staff");

        migrationBuilder.DropSchema(
            name: "staff");
    }
}
