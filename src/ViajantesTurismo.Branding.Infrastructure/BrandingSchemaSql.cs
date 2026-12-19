using Microsoft.EntityFrameworkCore.Migrations;

namespace ViajantesTurismo.Branding.Infrastructure;

/// <summary>
/// Holds the Branding DDL that the EF Core model cannot express. <c>InitialBranding</c> calls <see cref="Apply" /> at the
/// end of <c>Up</c>.
/// </summary>
internal static class BrandingSchemaSql
{
    private const string OutboxPayloadLengthConstraint = "CK_BrandingOutbox_PayloadLength";
    private const string OutboxTable = "outbox_messages";

    /// <summary>Creates the Branding objects outside the EF Core model after the model tables exist.</summary>
    /// <param name="migrationBuilder">The builder of the migration that creates the Branding schema.</param>
    internal static void Apply(MigrationBuilder migrationBuilder)
    {
        // WHY: The SharedKernel outbox storage configures this table, so the model does not declare its payload bound.
        migrationBuilder.AddCheckConstraint(
            name: OutboxPayloadLengthConstraint,
            schema: BrandingDbContext.SchemaName,
            table: OutboxTable,
            sql: "octet_length(\"Payload\") <= 65536");
    }
}
