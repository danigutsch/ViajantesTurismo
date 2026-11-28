using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ViajantesTurismo.Admin.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261128221619_AddSubjectRequestCustomerScope : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "CustomerAnonymized",
            schema: "privacy",
            table: "subject_requests",
            type: "boolean",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ErasedBookingNoteCount",
            schema: "privacy",
            table: "subject_requests",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "RestrictedFinancialRecordCount",
            schema: "privacy",
            table: "subject_requests",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "AnonymizedAt",
            table: "Customers",
            type: "timestamp with time zone",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "CustomerAnonymized",
            schema: "privacy",
            table: "subject_requests");

        migrationBuilder.DropColumn(
            name: "ErasedBookingNoteCount",
            schema: "privacy",
            table: "subject_requests");

        migrationBuilder.DropColumn(
            name: "RestrictedFinancialRecordCount",
            schema: "privacy",
            table: "subject_requests");

        migrationBuilder.DropColumn(
            name: "AnonymizedAt",
            table: "Customers");
    }
}
