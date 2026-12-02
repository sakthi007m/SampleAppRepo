using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeopleHub.Data.Migrations.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class TierOneConcurrencyAndCancellation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "cancelled_at",
                table: "leave_requests",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "cancelled_by_id",
                table: "leave_requests",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "leave_requests",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "employees",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "assets",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_leave_requests_cancelled_by_id",
                table: "leave_requests",
                column: "cancelled_by_id");

            migrationBuilder.AddForeignKey(
                name: "fk_leave_requests_employees_cancelled_by_id",
                table: "leave_requests",
                column: "cancelled_by_id",
                principalTable: "employees",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_leave_requests_employees_cancelled_by_id",
                table: "leave_requests");

            migrationBuilder.DropIndex(
                name: "ix_leave_requests_cancelled_by_id",
                table: "leave_requests");

            migrationBuilder.DropColumn(
                name: "cancelled_at",
                table: "leave_requests");

            migrationBuilder.DropColumn(
                name: "cancelled_by_id",
                table: "leave_requests");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "leave_requests");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "assets");
        }
    }
}
