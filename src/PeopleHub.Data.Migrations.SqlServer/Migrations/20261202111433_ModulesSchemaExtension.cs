using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeopleHub.Data.Migrations.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class ModulesSchemaExtension : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_tasks_assignee_id",
                table: "tasks");

            migrationBuilder.DropIndex(
                name: "ix_tasks_project_id",
                table: "tasks");

            migrationBuilder.AddColumn<string>(
                name: "priority",
                table: "tasks",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Medium");

            migrationBuilder.AddColumn<int>(
                name: "progress_percent",
                table: "tasks",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "tasks",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "acknowledged_at",
                table: "performance_reviews",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "cycle_id",
                table: "performance_reviews",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "finalized_at",
                table: "performance_reviews",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "manager_feedback",
                table: "performance_reviews",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "performance_reviews",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "self_assessed_at",
                table: "performance_reviews",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "self_assessment",
                table: "performance_reviews",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "employee_id",
                table: "job_applications",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "duration_minutes",
                table: "interviews",
                type: "int",
                nullable: false,
                defaultValue: 60);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "goals",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "receipt_reference",
                table: "expenses",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "reimbursed_at",
                table: "expenses",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "reimbursed_by_id",
                table: "expenses",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rejection_reason",
                table: "expenses",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "attendance_corrections",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    employee_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    attendance_record_id = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    requested_check_in = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    requested_check_out = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    reviewer_id = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    review_note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    reviewed_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_attendance_corrections", x => x.id);
                    table.CheckConstraint("ck_attendance_corrections_times", "requested_check_in IS NOT NULL OR requested_check_out IS NOT NULL");
                    table.ForeignKey(
                        name: "fk_attendance_corrections_attendance_attendance_record_id",
                        column: x => x.attendance_record_id,
                        principalTable: "attendance",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_attendance_corrections_employees_employee_id",
                        column: x => x.employee_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_attendance_corrections_employees_reviewer_id",
                        column: x => x.reviewer_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "expense_approval_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    expense_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    actor_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    action = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_expense_approval_events", x => x.id);
                    table.ForeignKey(
                        name: "fk_expense_approval_events_employees_actor_id",
                        column: x => x.actor_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_expense_approval_events_expenses_expense_id",
                        column: x => x.expense_id,
                        principalTable: "expenses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "expense_idempotency_keys",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    expense_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    operation = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_expense_idempotency_keys", x => x.id);
                    table.ForeignKey(
                        name: "fk_expense_idempotency_keys_expenses_expense_id",
                        column: x => x.expense_id,
                        principalTable: "expenses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "holidays",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    location = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_holidays", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "notification_preferences",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    employee_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    type = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    in_app_enabled = table.Column<bool>(type: "bit", nullable: false),
                    email_enabled = table.Column<bool>(type: "bit", nullable: false),
                    push_enabled = table.Column<bool>(type: "bit", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notification_preferences", x => x.id);
                    table.ForeignKey(
                        name: "fk_notification_preferences_employees_employee_id",
                        column: x => x.employee_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "offers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    job_application_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    salary = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    currency = table.Column<string>(type: "nchar(3)", fixedLength: true, maxLength: 3, nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    expires_on = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_offers", x => x.id);
                    table.CheckConstraint("ck_offers_salary_nonnegative", "salary >= 0");
                    table.ForeignKey(
                        name: "fk_offers_job_applications_job_application_id",
                        column: x => x.job_application_id,
                        principalTable: "job_applications",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "onboarding_checklists",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    employee_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    job_application_id = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_onboarding_checklists", x => x.id);
                    table.ForeignKey(
                        name: "fk_onboarding_checklists_employees_employee_id",
                        column: x => x.employee_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_onboarding_checklists_job_applications_job_application_id",
                        column: x => x.job_application_id,
                        principalTable: "job_applications",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "person_documents",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    candidate_id = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    employee_id = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    document_type = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    file_name = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    storage_reference = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    content_type = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    size_bytes = table.Column<long>(type: "bigint", nullable: true),
                    uploaded_by_id = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_person_documents", x => x.id);
                    table.CheckConstraint("ck_person_documents_owner", "(candidate_id IS NOT NULL AND employee_id IS NULL) OR (candidate_id IS NULL AND employee_id IS NOT NULL)");
                    table.CheckConstraint("ck_person_documents_size", "size_bytes IS NULL OR size_bytes >= 0");
                    table.ForeignKey(
                        name: "fk_person_documents_candidates_candidate_id",
                        column: x => x.candidate_id,
                        principalTable: "candidates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_person_documents_employees_employee_id",
                        column: x => x.employee_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_person_documents_employees_uploaded_by_id",
                        column: x => x.uploaded_by_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "review_cycles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    period_start = table.Column<DateOnly>(type: "date", nullable: false),
                    period_end = table.Column<DateOnly>(type: "date", nullable: false),
                    self_assessment_due_on = table.Column<DateOnly>(type: "date", nullable: false),
                    manager_review_due_on = table.Column<DateOnly>(type: "date", nullable: false),
                    row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_review_cycles", x => x.id);
                    table.CheckConstraint("ck_review_cycles_dates", "period_end >= period_start AND self_assessment_due_on >= period_start AND manager_review_due_on >= self_assessment_due_on");
                });

            migrationBuilder.CreateTable(
                name: "task_activities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    task_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    actor_id = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    action = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    old_value = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    new_value = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_task_activities", x => x.id);
                    table.ForeignKey(
                        name: "fk_task_activities_employees_actor_id",
                        column: x => x.actor_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_task_activities_tasks_task_id",
                        column: x => x.task_id,
                        principalTable: "tasks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "task_comments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    task_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    author_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    body = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_task_comments", x => x.id);
                    table.ForeignKey(
                        name: "fk_task_comments_employees_author_id",
                        column: x => x.author_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_task_comments_tasks_task_id",
                        column: x => x.task_id,
                        principalTable: "tasks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "onboarding_tasks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    checklist_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    title = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    assignee_id = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    due_date = table.Column<DateOnly>(type: "date", nullable: true),
                    status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_onboarding_tasks", x => x.id);
                    table.ForeignKey(
                        name: "fk_onboarding_tasks_employees_assignee_id",
                        column: x => x.assignee_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_onboarding_tasks_onboarding_checklists_checklist_id",
                        column: x => x.checklist_id,
                        principalTable: "onboarding_checklists",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_tasks_assignee_id_status",
                table: "tasks",
                columns: new[] { "assignee_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_tasks_due_date",
                table: "tasks",
                column: "due_date");

            migrationBuilder.CreateIndex(
                name: "ix_tasks_project_id_status",
                table: "tasks",
                columns: new[] { "project_id", "status" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_tasks_progress",
                table: "tasks",
                sql: "progress_percent >= 0 AND progress_percent <= 100");

            migrationBuilder.CreateIndex(
                name: "ix_performance_reviews_cycle_id",
                table: "performance_reviews",
                column: "cycle_id");

            migrationBuilder.CreateIndex(
                name: "ux_performance_reviews_employee_cycle",
                table: "performance_reviews",
                columns: new[] { "employee_id", "cycle_id" },
                unique: true,
                filter: "\"cycle_id\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_recipient_id_created_at",
                table: "notifications",
                columns: new[] { "recipient_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_job_applications_employee_id",
                table: "job_applications",
                column: "employee_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_interviews_duration",
                table: "interviews",
                sql: "duration_minutes > 0");

            migrationBuilder.CreateIndex(
                name: "ix_expenses_reimbursed_by_id",
                table: "expenses",
                column: "reimbursed_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_attendance_corrections_attendance_record_id",
                table: "attendance_corrections",
                column: "attendance_record_id");

            migrationBuilder.CreateIndex(
                name: "ix_attendance_corrections_employee_id_date",
                table: "attendance_corrections",
                columns: new[] { "employee_id", "date" });

            migrationBuilder.CreateIndex(
                name: "ix_attendance_corrections_reviewer_id",
                table: "attendance_corrections",
                column: "reviewer_id");

            migrationBuilder.CreateIndex(
                name: "ix_attendance_corrections_status",
                table: "attendance_corrections",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ix_expense_approval_events_actor_id",
                table: "expense_approval_events",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "ix_expense_approval_events_expense_id_created_at",
                table: "expense_approval_events",
                columns: new[] { "expense_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_expense_idempotency_keys_expense_id_key_operation",
                table: "expense_idempotency_keys",
                columns: new[] { "expense_id", "key", "operation" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_holidays_date",
                table: "holidays",
                column: "date",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_notification_preferences_employee_id_type",
                table: "notification_preferences",
                columns: new[] { "employee_id", "type" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_offers_job_application_id_status",
                table: "offers",
                columns: new[] { "job_application_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_onboarding_checklists_employee_id",
                table: "onboarding_checklists",
                column: "employee_id");

            migrationBuilder.CreateIndex(
                name: "ix_onboarding_checklists_job_application_id",
                table: "onboarding_checklists",
                column: "job_application_id");

            migrationBuilder.CreateIndex(
                name: "ix_onboarding_tasks_assignee_id",
                table: "onboarding_tasks",
                column: "assignee_id");

            migrationBuilder.CreateIndex(
                name: "ix_onboarding_tasks_checklist_id_status",
                table: "onboarding_tasks",
                columns: new[] { "checklist_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_person_documents_candidate_id",
                table: "person_documents",
                column: "candidate_id");

            migrationBuilder.CreateIndex(
                name: "ix_person_documents_employee_id",
                table: "person_documents",
                column: "employee_id");

            migrationBuilder.CreateIndex(
                name: "ix_person_documents_uploaded_by_id",
                table: "person_documents",
                column: "uploaded_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_review_cycles_name",
                table: "review_cycles",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_task_activities_actor_id",
                table: "task_activities",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "ix_task_activities_task_id_created_at",
                table: "task_activities",
                columns: new[] { "task_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_task_comments_author_id",
                table: "task_comments",
                column: "author_id");

            migrationBuilder.CreateIndex(
                name: "ix_task_comments_task_id",
                table: "task_comments",
                column: "task_id");

            migrationBuilder.AddForeignKey(
                name: "fk_expenses_employees_reimbursed_by_id",
                table: "expenses",
                column: "reimbursed_by_id",
                principalTable: "employees",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_job_applications_employees_employee_id",
                table: "job_applications",
                column: "employee_id",
                principalTable: "employees",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_performance_reviews_review_cycles_cycle_id",
                table: "performance_reviews",
                column: "cycle_id",
                principalTable: "review_cycles",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_expenses_employees_reimbursed_by_id",
                table: "expenses");

            migrationBuilder.DropForeignKey(
                name: "fk_job_applications_employees_employee_id",
                table: "job_applications");

            migrationBuilder.DropForeignKey(
                name: "fk_performance_reviews_review_cycles_cycle_id",
                table: "performance_reviews");

            migrationBuilder.DropTable(
                name: "attendance_corrections");

            migrationBuilder.DropTable(
                name: "expense_approval_events");

            migrationBuilder.DropTable(
                name: "expense_idempotency_keys");

            migrationBuilder.DropTable(
                name: "holidays");

            migrationBuilder.DropTable(
                name: "notification_preferences");

            migrationBuilder.DropTable(
                name: "offers");

            migrationBuilder.DropTable(
                name: "onboarding_tasks");

            migrationBuilder.DropTable(
                name: "person_documents");

            migrationBuilder.DropTable(
                name: "review_cycles");

            migrationBuilder.DropTable(
                name: "task_activities");

            migrationBuilder.DropTable(
                name: "task_comments");

            migrationBuilder.DropTable(
                name: "onboarding_checklists");

            migrationBuilder.DropIndex(
                name: "ix_tasks_assignee_id_status",
                table: "tasks");

            migrationBuilder.DropIndex(
                name: "ix_tasks_due_date",
                table: "tasks");

            migrationBuilder.DropIndex(
                name: "ix_tasks_project_id_status",
                table: "tasks");

            migrationBuilder.DropCheckConstraint(
                name: "ck_tasks_progress",
                table: "tasks");

            migrationBuilder.DropIndex(
                name: "ix_performance_reviews_cycle_id",
                table: "performance_reviews");

            migrationBuilder.DropIndex(
                name: "ux_performance_reviews_employee_cycle",
                table: "performance_reviews");

            migrationBuilder.DropIndex(
                name: "ix_notifications_recipient_id_created_at",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "ix_job_applications_employee_id",
                table: "job_applications");

            migrationBuilder.DropCheckConstraint(
                name: "ck_interviews_duration",
                table: "interviews");

            migrationBuilder.DropIndex(
                name: "ix_expenses_reimbursed_by_id",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "priority",
                table: "tasks");

            migrationBuilder.DropColumn(
                name: "progress_percent",
                table: "tasks");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "tasks");

            migrationBuilder.DropColumn(
                name: "acknowledged_at",
                table: "performance_reviews");

            migrationBuilder.DropColumn(
                name: "cycle_id",
                table: "performance_reviews");

            migrationBuilder.DropColumn(
                name: "finalized_at",
                table: "performance_reviews");

            migrationBuilder.DropColumn(
                name: "manager_feedback",
                table: "performance_reviews");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "performance_reviews");

            migrationBuilder.DropColumn(
                name: "self_assessed_at",
                table: "performance_reviews");

            migrationBuilder.DropColumn(
                name: "self_assessment",
                table: "performance_reviews");

            migrationBuilder.DropColumn(
                name: "employee_id",
                table: "job_applications");

            migrationBuilder.DropColumn(
                name: "duration_minutes",
                table: "interviews");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "goals");

            migrationBuilder.DropColumn(
                name: "receipt_reference",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "reimbursed_at",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "reimbursed_by_id",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "rejection_reason",
                table: "expenses");

            migrationBuilder.CreateIndex(
                name: "ix_tasks_assignee_id",
                table: "tasks",
                column: "assignee_id");

            migrationBuilder.CreateIndex(
                name: "ix_tasks_project_id",
                table: "tasks",
                column: "project_id");
        }
    }
}
