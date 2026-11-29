using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ViajantesTurismo.Admin.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261129231901_RecordDocumentRevisionTravelers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid[]>(
            name: "TravelerCustomerIds",
            table: "DocumentDrafts",
            type: "uuid[]",
            nullable: false,
            defaultValue: new Guid[0]);

        // Existing revisions get the travelers their booking names now. A traveler who left the booking before this
        // migration is not recoverable from the stored data. Tour documents name no traveler and stay empty.
        migrationBuilder.Sql("""
            UPDATE "DocumentDrafts" AS revision
            SET "TravelerCustomerIds" = CASE
                    WHEN booking."CompanionCustomer_CustomerId" IS NULL
                        THEN ARRAY[booking."PrincipalCustomer_CustomerId"]
                    ELSE ARRAY[booking."PrincipalCustomer_CustomerId", booking."CompanionCustomer_CustomerId"]
                END
            FROM "Booking" AS booking
            WHERE revision."BookingId" = booking."Id"
              AND cardinality(revision."TravelerCustomerIds") = 0;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "TravelerCustomerIds",
            table: "DocumentDrafts");
    }
}
