using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeopleHub.Data.Migrations.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class TimesheetReviewAndPositiveHours : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_timesheet_entries_hours",
                table: "timesheet_entries");

            migrationBuilder.AddColumn<Guid>(
                name: "rejected_by_id",
                table: "timesheets",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rejection_reason",
                table: "timesheets",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_timesheets_rejected_by_id",
                table: "timesheets",
                column: "rejected_by_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_timesheet_entries_hours",
                table: "timesheet_entries",
                sql: "hours > 0 AND hours <= 24");

            migrationBuilder.AddForeignKey(
                name: "fk_timesheets_employees_rejected_by_id",
                table: "timesheets",
                column: "rejected_by_id",
                principalTable: "employees",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_timesheets_employees_rejected_by_id",
                table: "timesheets");

            migrationBuilder.DropIndex(
                name: "ix_timesheets_rejected_by_id",
                table: "timesheets");

            migrationBuilder.DropCheckConstraint(
                name: "ck_timesheet_entries_hours",
                table: "timesheet_entries");

            migrationBuilder.DropColumn(
                name: "rejected_by_id",
                table: "timesheets");

            migrationBuilder.DropColumn(
                name: "rejection_reason",
                table: "timesheets");

            migrationBuilder.AddCheckConstraint(
                name: "ck_timesheet_entries_hours",
                table: "timesheet_entries",
                sql: "hours >= 0 AND hours <= 24");
        }
    }
}
