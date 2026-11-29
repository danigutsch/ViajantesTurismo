using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ViajantesTurismo.Admin.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261128233009_AddMessagingControlAudit : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "operations");

        migrationBuilder.CreateTable(
            name: "messaging_control_audit",
            schema: "operations",
            columns: table => new
            {
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                Action = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                EventId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                ActorId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_messaging_control_audit", x => x.RequestId);
            });

        migrationBuilder.CreateIndex(
            name: "IX_messaging_control_audit_EventId_OccurredAtUtc",
            schema: "operations",
            table: "messaging_control_audit",
            columns: new[] { "EventId", "OccurredAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "messaging_control_audit",
            schema: "operations");

        migrationBuilder.DropSchema(
            name: "operations");
    }
}
