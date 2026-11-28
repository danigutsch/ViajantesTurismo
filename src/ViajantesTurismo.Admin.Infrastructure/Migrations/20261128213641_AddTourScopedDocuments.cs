using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ViajantesTurismo.Admin.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261128213641_AddTourScopedDocuments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<Guid>(
            name: "BookingId",
            table: "DocumentLineages",
            type: "uuid",
            nullable: true,
            oldClrType: typeof(Guid),
            oldType: "uuid");

        migrationBuilder.AddColumn<Guid>(
            name: "TourId",
            table: "DocumentLineages",
            type: "uuid",
            nullable: true);

        migrationBuilder.AlterColumn<Guid>(
            name: "BookingId",
            table: "DocumentDrafts",
            type: "uuid",
            nullable: true,
            oldClrType: typeof(Guid),
            oldType: "uuid");

        migrationBuilder.AddColumn<Guid>(
            name: "TourId",
            table: "DocumentDrafts",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "TourId",
            table: "DocumentAuditRecords",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "UX_DocumentLineages_TourId_Type",
            table: "DocumentLineages",
            columns: new[] { "TourId", "Type" },
            unique: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_DocumentLineages_BookingOrTour",
            table: "DocumentLineages",
            sql: "(\"BookingId\" IS NULL) <> (\"TourId\" IS NULL)");

        migrationBuilder.CreateIndex(
            name: "UX_DocumentDrafts_TourId_Type_Revision",
            table: "DocumentDrafts",
            columns: new[] { "TourId", "Type", "Revision" },
            unique: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_DocumentDrafts_BookingOrTour",
            table: "DocumentDrafts",
            sql: "(\"BookingId\" IS NULL) <> (\"TourId\" IS NULL)");

        // Tour documents have no booking; the check constraints above require exactly one source.
        migrationBuilder.Sql(
            """
            CREATE OR REPLACE FUNCTION public."EnforceDocumentDraftBookingEligibility"()
            RETURNS trigger LANGUAGE plpgsql AS $$
            DECLARE booking_status text;
            BEGIN
                IF NEW."BookingId" IS NULL THEN
                    RETURN NEW;
                END IF;

                SELECT "Status" INTO booking_status FROM public."Booking" WHERE "Id" = NEW."BookingId" FOR SHARE;
                IF NOT FOUND OR
                    (NEW."Type" = 'PaymentInstructions' AND booking_status NOT IN ('Pending', 'Confirmed', 'Completed')) OR
                    (NEW."Type" <> 'PaymentInstructions' AND booking_status NOT IN ('Confirmed', 'Completed')) THEN
                    RAISE EXCEPTION USING ERRCODE = '23514', CONSTRAINT = 'CK_DocumentDrafts_BookingEligibility', MESSAGE = 'The document booking is ineligible.';
                END IF;
                RETURN NEW;
            END;
            $$;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            CREATE OR REPLACE FUNCTION public."EnforceDocumentDraftBookingEligibility"()
            RETURNS trigger LANGUAGE plpgsql AS $$
            DECLARE booking_status text;
            BEGIN
                SELECT "Status" INTO booking_status FROM public."Booking" WHERE "Id" = NEW."BookingId" FOR SHARE;
                IF NOT FOUND OR
                    (NEW."Type" = 'PaymentInstructions' AND booking_status NOT IN ('Pending', 'Confirmed', 'Completed')) OR
                    (NEW."Type" <> 'PaymentInstructions' AND booking_status NOT IN ('Confirmed', 'Completed')) THEN
                    RAISE EXCEPTION USING ERRCODE = '23514', CONSTRAINT = 'CK_DocumentDrafts_BookingEligibility', MESSAGE = 'The document booking is ineligible.';
                END IF;
                RETURN NEW;
            END;
            $$;
            """);

        migrationBuilder.DropIndex(
            name: "UX_DocumentLineages_TourId_Type",
            table: "DocumentLineages");

        migrationBuilder.DropCheckConstraint(
            name: "CK_DocumentLineages_BookingOrTour",
            table: "DocumentLineages");

        migrationBuilder.DropIndex(
            name: "UX_DocumentDrafts_TourId_Type_Revision",
            table: "DocumentDrafts");

        migrationBuilder.DropCheckConstraint(
            name: "CK_DocumentDrafts_BookingOrTour",
            table: "DocumentDrafts");

        migrationBuilder.DropColumn(
            name: "TourId",
            table: "DocumentLineages");

        migrationBuilder.DropColumn(
            name: "TourId",
            table: "DocumentDrafts");

        migrationBuilder.DropColumn(
            name: "TourId",
            table: "DocumentAuditRecords");

        // EF scaffolds an empty-Guid default here to backfill nulls. The predecessor has no default, a
        // default would not backfill existing rows anyway, and rollback requires that no tour document exists.
        migrationBuilder.AlterColumn<Guid>(
            name: "BookingId",
            table: "DocumentLineages",
            type: "uuid",
            nullable: false,
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);

        migrationBuilder.AlterColumn<Guid>(
            name: "BookingId",
            table: "DocumentDrafts",
            type: "uuid",
            nullable: false,
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);
    }
}
