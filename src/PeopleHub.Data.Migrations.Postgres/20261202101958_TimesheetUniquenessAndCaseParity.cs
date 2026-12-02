using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeopleHub.Data.Migrations.Postgres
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
                type: "timestamp with time zone",
                nullable: true);

            // Data prep so the unique indexes and case rules apply to existing rows safely.
            migrationBuilder.Sql("UPDATE timesheets SET first_submitted_at = submitted_at WHERE first_submitted_at IS NULL AND submitted_at IS NOT NULL;");

            // Merge duplicate (timesheet, project, task, day) entries into the oldest one (hours capped at 24);
            // removed rows are kept in timesheet_entries_dedupe_archive.
            migrationBuilder.Sql(@"
CREATE TABLE IF NOT EXISTS timesheet_entries_dedupe_archive (LIKE timesheet_entries);
CREATE TEMP TABLE tmp_entry_rank ON COMMIT DROP AS
SELECT id,
       ROW_NUMBER() OVER (PARTITION BY timesheet_id, project_id, task_id, work_date ORDER BY created_at, id) AS rn,
       SUM(hours) OVER (PARTITION BY timesheet_id, project_id, task_id, work_date) AS total
FROM timesheet_entries;
UPDATE timesheet_entries e SET hours = LEAST(24, r.total) FROM tmp_entry_rank r WHERE e.id = r.id AND r.rn = 1 AND r.total <> e.hours;
INSERT INTO timesheet_entries_dedupe_archive SELECT e.* FROM timesheet_entries e JOIN tmp_entry_rank r ON r.id = e.id WHERE r.rn > 1;
DELETE FROM timesheet_entries e USING tmp_entry_rank r WHERE e.id = r.id AND r.rn > 1;");

            // Stored casing: email lower, code upper (skipped for rows that would collide with another row).
            migrationBuilder.Sql(@"
UPDATE employees e SET email = lower(btrim(e.email))
WHERE e.email <> lower(btrim(e.email))
  AND NOT EXISTS (SELECT 1 FROM employees o WHERE o.id <> e.id AND lower(btrim(o.email)) = lower(btrim(e.email)));
UPDATE employees e SET code = upper(btrim(e.code))
WHERE e.code <> upper(btrim(e.code))
  AND NOT EXISTS (SELECT 1 FROM employees o WHERE o.id <> e.id AND upper(btrim(o.code)) = upper(btrim(e.code)));");

            migrationBuilder.CreateIndex(
                name: "ux_timesheet_entries_no_task",
                table: "timesheet_entries",
                columns: new[] { "timesheet_id", "project_id", "work_date" },
                unique: true,
                filter: "\"task_id\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "ux_timesheet_entries_task",
                table: "timesheet_entries",
                columns: new[] { "timesheet_id", "project_id", "task_id", "work_date" },
                unique: true,
                filter: "\"task_id\" IS NOT NULL");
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
