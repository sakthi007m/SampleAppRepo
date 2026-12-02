using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeopleHub.Data.Migrations.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class TimesheetUniquenessAndCaseParity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "first_submitted_at",
                table: "timesheets",
                type: "datetimeoffset",
                nullable: true);

            // Data prep so the unique indexes and case rules apply to existing rows safely.
            migrationBuilder.Sql("UPDATE timesheets SET first_submitted_at = submitted_at WHERE first_submitted_at IS NULL AND submitted_at IS NOT NULL;");

            // Merge duplicate (timesheet, project, task, day) entries into the oldest one (hours capped at 24);
            // removed rows are kept in timesheet_entries_dedupe_archive.
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'timesheet_entries_dedupe_archive', N'U') IS NULL
    SELECT * INTO timesheet_entries_dedupe_archive FROM timesheet_entries WHERE 1 = 0;
SELECT id,
       ROW_NUMBER() OVER (PARTITION BY timesheet_id, project_id, task_id, work_date ORDER BY created_at, id) AS rn,
       SUM(hours) OVER (PARTITION BY timesheet_id, project_id, task_id, work_date) AS total
INTO #entry_rank FROM timesheet_entries;
UPDATE e SET hours = CASE WHEN r.total > 24 THEN 24 ELSE r.total END
FROM timesheet_entries e JOIN #entry_rank r ON r.id = e.id WHERE r.rn = 1 AND r.total <> e.hours;
INSERT INTO timesheet_entries_dedupe_archive (id, created_at, updated_at, timesheet_id, project_id, task_id, work_date, hours, notes)
SELECT e.id, e.created_at, e.updated_at, e.timesheet_id, e.project_id, e.task_id, e.work_date, e.hours, e.notes
FROM timesheet_entries e JOIN #entry_rank r ON r.id = e.id WHERE r.rn > 1;
DELETE e FROM timesheet_entries e JOIN #entry_rank r ON r.id = e.id WHERE r.rn > 1;
DROP TABLE #entry_rank;");

            // Stored casing: email lower, code upper (skipped for rows that would collide with another row).
            migrationBuilder.Sql(@"
UPDATE e SET email = LOWER(LTRIM(RTRIM(e.email)))
FROM employees e
WHERE e.email <> LOWER(LTRIM(RTRIM(e.email))) COLLATE Latin1_General_BIN2
  AND NOT EXISTS (SELECT 1 FROM employees o WHERE o.id <> e.id AND LOWER(LTRIM(RTRIM(o.email))) = LOWER(LTRIM(RTRIM(e.email))));
UPDATE e SET code = UPPER(LTRIM(RTRIM(e.code)))
FROM employees e
WHERE e.code <> UPPER(LTRIM(RTRIM(e.code))) COLLATE Latin1_General_BIN2
  AND NOT EXISTS (SELECT 1 FROM employees o WHERE o.id <> e.id AND UPPER(LTRIM(RTRIM(o.code))) = UPPER(LTRIM(RTRIM(e.code))));");

            migrationBuilder.CreateIndex(
                name: "ux_timesheet_entries_no_task",
                table: "timesheet_entries",
                columns: new[] { "timesheet_id", "project_id", "work_date" },
                unique: true,
                filter: "[task_id] IS NULL");

            migrationBuilder.CreateIndex(
                name: "ux_timesheet_entries_task",
                table: "timesheet_entries",
                columns: new[] { "timesheet_id", "project_id", "task_id", "work_date" },
                unique: true,
                filter: "[task_id] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_timesheet_entries_no_task",
                table: "timesheet_entries");

            migrationBuilder.DropIndex(
                name: "ux_timesheet_entries_task",
                table: "timesheet_entries");

            migrationBuilder.DropColumn(
                name: "first_submitted_at",
                table: "timesheets");
        }
    }
}
