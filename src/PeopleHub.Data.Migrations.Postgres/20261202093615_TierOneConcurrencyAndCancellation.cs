using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeopleHub.Data.Migrations.Postgres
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
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "cancelled_by_id",
                table: "leave_requests",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "leave_requests",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "employees",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "assets",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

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
                name: "xmin",
                table: "leave_requests");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "assets");
        }
    }
}
