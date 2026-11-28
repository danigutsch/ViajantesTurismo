using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ViajantesTurismo.Admin.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261128192043_AddBrandingRecoveryActions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "recovery_actions",
            schema: "branding_projection",
            columns: table => new
            {
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ActorId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Reason = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                IncidentReference = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                ExpectedEpoch = table.Column<Guid>(type: "uuid", nullable: true),
                ExpectedRevision = table.Column<long>(type: "bigint", nullable: true),
                EventId = table.Column<Guid>(type: "uuid", nullable: true),
                TargetEpoch = table.Column<Guid>(type: "uuid", nullable: true),
                TargetRevision = table.Column<long>(type: "bigint", nullable: true),
                OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_recovery_actions", x => x.RequestId);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "recovery_actions",
            schema: "branding_projection");
    }
}
