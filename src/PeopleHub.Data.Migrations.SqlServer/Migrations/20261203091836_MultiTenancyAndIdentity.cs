using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeopleHub.Data.Migrations.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class MultiTenancyAndIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_review_cycles_name",
                table: "review_cycles");

            migrationBuilder.DropIndex(
                name: "ix_projects_code",
                table: "projects");

            migrationBuilder.DropIndex(
                name: "ux_payroll_runs_period_active",
                table: "payroll_runs");

            migrationBuilder.DropIndex(
                name: "ix_leave_types_name",
                table: "leave_types");

            migrationBuilder.DropIndex(
                name: "ix_holidays_date",
                table: "holidays");

            migrationBuilder.DropIndex(
                name: "ix_employees_code",
                table: "employees");

            migrationBuilder.DropIndex(
                name: "ix_employees_email",
                table: "employees");

            migrationBuilder.DropIndex(
                name: "ix_designations_title",
                table: "designations");

            migrationBuilder.DropIndex(
                name: "ix_departments_name",
                table: "departments");

            migrationBuilder.DropIndex(
                name: "ix_candidates_email",
                table: "candidates");

            migrationBuilder.DropIndex(
                name: "ix_assets_tag",
                table: "assets");

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "timesheets",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "timesheet_entries",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "tasks",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "task_comments",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "task_activities",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "salary_structures",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "review_cycles",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "projects",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "project_assignments",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "person_documents",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "performance_reviews",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "payslips",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "payroll_runs",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "onboarding_tasks",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "onboarding_checklists",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "offers",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "notifications",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "notification_preferences",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "leave_types",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "leave_requests",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "leave_balances",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "job_openings",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "job_applications",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "interviews",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "holidays",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "goals",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "expenses",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "expense_idempotency_keys",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "expense_approval_events",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "employees",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "designations",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "departments",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "candidates",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "audit_logs",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "attendance_corrections",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "attendance",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "assets",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "asset_assignments",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "permissions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_permissions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "tenants",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    slug = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    is_active = table.Column<bool>(type: "bit", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tenants", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "roles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_roles", x => x.id);
                    table.ForeignKey(
                        name: "fk_roles_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "role_permissions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    role_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    permission_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_role_permissions", x => x.id);
                    table.ForeignKey(
                        name: "fk_role_permissions_permissions_permission_id",
                        column: x => x.permission_id,
                        principalTable: "permissions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_role_permissions_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_role_permissions_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "user_accounts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    email = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                    password_hash = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    role_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    employee_id = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    is_active = table.Column<bool>(type: "bit", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_accounts", x => x.id);
                    table.ForeignKey(
                        name: "fk_user_accounts_employees_employee_id",
                        column: x => x.employee_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_user_accounts_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_user_accounts_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_timesheets_tenant_id",
                table: "timesheets",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_timesheet_entries_tenant_id",
                table: "timesheet_entries",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_tasks_tenant_id",
                table: "tasks",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_task_comments_tenant_id",
                table: "task_comments",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_task_activities_tenant_id",
                table: "task_activities",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_salary_structures_tenant_id",
                table: "salary_structures",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_review_cycles_tenant_id",
                table: "review_cycles",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_review_cycles_tenant_id_name",
                table: "review_cycles",
                columns: new[] { "tenant_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_projects_tenant_id",
                table: "projects",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_projects_tenant_id_code",
                table: "projects",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_project_assignments_tenant_id",
                table: "project_assignments",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_person_documents_tenant_id",
                table: "person_documents",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_performance_reviews_tenant_id",
                table: "performance_reviews",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_payslips_tenant_id",
                table: "payslips",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_payroll_runs_tenant_id",
                table: "payroll_runs",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ux_payroll_runs_period_active",
                table: "payroll_runs",
                columns: new[] { "tenant_id", "period_start", "period_end" },
                unique: true,
                filter: "[status] <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "ix_onboarding_tasks_tenant_id",
                table: "onboarding_tasks",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_onboarding_checklists_tenant_id",
                table: "onboarding_checklists",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_offers_tenant_id",
                table: "offers",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_tenant_id",
                table: "notifications",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_notification_preferences_tenant_id",
                table: "notification_preferences",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_leave_types_tenant_id",
                table: "leave_types",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_leave_types_tenant_id_name",
                table: "leave_types",
                columns: new[] { "tenant_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_leave_requests_tenant_id",
                table: "leave_requests",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_leave_balances_tenant_id",
                table: "leave_balances",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_job_openings_tenant_id",
                table: "job_openings",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_job_applications_tenant_id",
                table: "job_applications",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_interviews_tenant_id",
                table: "interviews",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_holidays_tenant_id",
                table: "holidays",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_holidays_tenant_id_date",
                table: "holidays",
                columns: new[] { "tenant_id", "date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_goals_tenant_id",
                table: "goals",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_expenses_tenant_id",
                table: "expenses",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_expense_idempotency_keys_tenant_id",
                table: "expense_idempotency_keys",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_expense_approval_events_tenant_id",
                table: "expense_approval_events",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_employees_tenant_id",
                table: "employees",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_employees_tenant_id_code",
                table: "employees",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_employees_tenant_id_email",
                table: "employees",
                columns: new[] { "tenant_id", "email" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_designations_tenant_id",
                table: "designations",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_designations_tenant_id_title",
                table: "designations",
                columns: new[] { "tenant_id", "title" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_departments_tenant_id",
                table: "departments",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_departments_tenant_id_name",
                table: "departments",
                columns: new[] { "tenant_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_candidates_tenant_id",
                table: "candidates",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_candidates_tenant_id_email",
                table: "candidates",
                columns: new[] { "tenant_id", "email" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_tenant_id",
                table: "audit_logs",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_attendance_corrections_tenant_id",
                table: "attendance_corrections",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_attendance_tenant_id",
                table: "attendance",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_assets_tenant_id",
                table: "assets",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_assets_tenant_id_tag",
                table: "assets",
                columns: new[] { "tenant_id", "tag" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_asset_assignments_tenant_id",
                table: "asset_assignments",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_permissions_code",
                table: "permissions",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_role_permissions_permission_id",
                table: "role_permissions",
                column: "permission_id");

            migrationBuilder.CreateIndex(
                name: "ix_role_permissions_role_id_permission_id",
                table: "role_permissions",
                columns: new[] { "role_id", "permission_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_role_permissions_tenant_id",
                table: "role_permissions",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_roles_tenant_id",
                table: "roles",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_roles_tenant_id_name",
                table: "roles",
                columns: new[] { "tenant_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tenants_slug",
                table: "tenants",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_user_accounts_employee_id",
                table: "user_accounts",
                column: "employee_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_accounts_role_id",
                table: "user_accounts",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_accounts_tenant_id",
                table: "user_accounts",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_accounts_tenant_id_email",
                table: "user_accounts",
                columns: new[] { "tenant_id", "email" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_asset_assignments_tenants_tenant_id",
                table: "asset_assignments",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_assets_tenants_tenant_id",
                table: "assets",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_attendance_tenants_tenant_id",
                table: "attendance",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_attendance_corrections_tenants_tenant_id",
                table: "attendance_corrections",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_audit_logs_tenants_tenant_id",
                table: "audit_logs",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_candidates_tenants_tenant_id",
                table: "candidates",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_departments_tenants_tenant_id",
                table: "departments",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_designations_tenants_tenant_id",
                table: "designations",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_employees_tenants_tenant_id",
                table: "employees",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_expense_approval_events_tenants_tenant_id",
                table: "expense_approval_events",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_expense_idempotency_keys_tenants_tenant_id",
                table: "expense_idempotency_keys",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_expenses_tenants_tenant_id",
                table: "expenses",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_goals_tenants_tenant_id",
                table: "goals",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_holidays_tenants_tenant_id",
                table: "holidays",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_interviews_tenants_tenant_id",
                table: "interviews",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_job_applications_tenants_tenant_id",
                table: "job_applications",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_job_openings_tenants_tenant_id",
                table: "job_openings",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_leave_balances_tenants_tenant_id",
                table: "leave_balances",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_leave_requests_tenants_tenant_id",
                table: "leave_requests",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_leave_types_tenants_tenant_id",
                table: "leave_types",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_notification_preferences_tenants_tenant_id",
                table: "notification_preferences",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_notifications_tenants_tenant_id",
                table: "notifications",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_offers_tenants_tenant_id",
                table: "offers",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_onboarding_checklists_tenants_tenant_id",
                table: "onboarding_checklists",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_onboarding_tasks_tenants_tenant_id",
                table: "onboarding_tasks",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_payroll_runs_tenants_tenant_id",
                table: "payroll_runs",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_payslips_tenants_tenant_id",
                table: "payslips",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_performance_reviews_tenants_tenant_id",
                table: "performance_reviews",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_person_documents_tenants_tenant_id",
                table: "person_documents",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_project_assignments_tenants_tenant_id",
                table: "project_assignments",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_projects_tenants_tenant_id",
                table: "projects",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_review_cycles_tenants_tenant_id",
                table: "review_cycles",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_salary_structures_tenants_tenant_id",
                table: "salary_structures",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_task_activities_tenants_tenant_id",
                table: "task_activities",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_task_comments_tenants_tenant_id",
                table: "task_comments",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_tasks_tenants_tenant_id",
                table: "tasks",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_timesheet_entries_tenants_tenant_id",
                table: "timesheet_entries",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_timesheets_tenants_tenant_id",
                table: "timesheets",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_asset_assignments_tenants_tenant_id",
                table: "asset_assignments");

            migrationBuilder.DropForeignKey(
                name: "fk_assets_tenants_tenant_id",
                table: "assets");

            migrationBuilder.DropForeignKey(
                name: "fk_attendance_tenants_tenant_id",
                table: "attendance");

            migrationBuilder.DropForeignKey(
                name: "fk_attendance_corrections_tenants_tenant_id",
                table: "attendance_corrections");

            migrationBuilder.DropForeignKey(
                name: "fk_audit_logs_tenants_tenant_id",
                table: "audit_logs");

            migrationBuilder.DropForeignKey(
                name: "fk_candidates_tenants_tenant_id",
                table: "candidates");

            migrationBuilder.DropForeignKey(
                name: "fk_departments_tenants_tenant_id",
                table: "departments");

            migrationBuilder.DropForeignKey(
                name: "fk_designations_tenants_tenant_id",
                table: "designations");

            migrationBuilder.DropForeignKey(
                name: "fk_employees_tenants_tenant_id",
                table: "employees");

            migrationBuilder.DropForeignKey(
                name: "fk_expense_approval_events_tenants_tenant_id",
                table: "expense_approval_events");

            migrationBuilder.DropForeignKey(
                name: "fk_expense_idempotency_keys_tenants_tenant_id",
                table: "expense_idempotency_keys");

            migrationBuilder.DropForeignKey(
                name: "fk_expenses_tenants_tenant_id",
                table: "expenses");

            migrationBuilder.DropForeignKey(
                name: "fk_goals_tenants_tenant_id",
                table: "goals");

            migrationBuilder.DropForeignKey(
                name: "fk_holidays_tenants_tenant_id",
                table: "holidays");

            migrationBuilder.DropForeignKey(
                name: "fk_interviews_tenants_tenant_id",
                table: "interviews");

            migrationBuilder.DropForeignKey(
                name: "fk_job_applications_tenants_tenant_id",
                table: "job_applications");

            migrationBuilder.DropForeignKey(
                name: "fk_job_openings_tenants_tenant_id",
                table: "job_openings");

            migrationBuilder.DropForeignKey(
                name: "fk_leave_balances_tenants_tenant_id",
                table: "leave_balances");

            migrationBuilder.DropForeignKey(
                name: "fk_leave_requests_tenants_tenant_id",
                table: "leave_requests");

            migrationBuilder.DropForeignKey(
                name: "fk_leave_types_tenants_tenant_id",
                table: "leave_types");

            migrationBuilder.DropForeignKey(
                name: "fk_notification_preferences_tenants_tenant_id",
                table: "notification_preferences");

            migrationBuilder.DropForeignKey(
                name: "fk_notifications_tenants_tenant_id",
                table: "notifications");

            migrationBuilder.DropForeignKey(
                name: "fk_offers_tenants_tenant_id",
                table: "offers");

            migrationBuilder.DropForeignKey(
                name: "fk_onboarding_checklists_tenants_tenant_id",
                table: "onboarding_checklists");

            migrationBuilder.DropForeignKey(
                name: "fk_onboarding_tasks_tenants_tenant_id",
                table: "onboarding_tasks");

            migrationBuilder.DropForeignKey(
                name: "fk_payroll_runs_tenants_tenant_id",
                table: "payroll_runs");

            migrationBuilder.DropForeignKey(
                name: "fk_payslips_tenants_tenant_id",
                table: "payslips");

            migrationBuilder.DropForeignKey(
                name: "fk_performance_reviews_tenants_tenant_id",
                table: "performance_reviews");

            migrationBuilder.DropForeignKey(
                name: "fk_person_documents_tenants_tenant_id",
                table: "person_documents");

            migrationBuilder.DropForeignKey(
                name: "fk_project_assignments_tenants_tenant_id",
                table: "project_assignments");

            migrationBuilder.DropForeignKey(
                name: "fk_projects_tenants_tenant_id",
                table: "projects");

            migrationBuilder.DropForeignKey(
                name: "fk_review_cycles_tenants_tenant_id",
                table: "review_cycles");

            migrationBuilder.DropForeignKey(
                name: "fk_salary_structures_tenants_tenant_id",
                table: "salary_structures");

            migrationBuilder.DropForeignKey(
                name: "fk_task_activities_tenants_tenant_id",
                table: "task_activities");

            migrationBuilder.DropForeignKey(
                name: "fk_task_comments_tenants_tenant_id",
                table: "task_comments");

            migrationBuilder.DropForeignKey(
                name: "fk_tasks_tenants_tenant_id",
                table: "tasks");

            migrationBuilder.DropForeignKey(
                name: "fk_timesheet_entries_tenants_tenant_id",
                table: "timesheet_entries");

            migrationBuilder.DropForeignKey(
                name: "fk_timesheets_tenants_tenant_id",
                table: "timesheets");

            migrationBuilder.DropTable(
                name: "role_permissions");

            migrationBuilder.DropTable(
                name: "user_accounts");

            migrationBuilder.DropTable(
                name: "permissions");

            migrationBuilder.DropTable(
                name: "roles");

            migrationBuilder.DropTable(
                name: "tenants");

            migrationBuilder.DropIndex(
                name: "ix_timesheets_tenant_id",
                table: "timesheets");

            migrationBuilder.DropIndex(
                name: "ix_timesheet_entries_tenant_id",
                table: "timesheet_entries");

            migrationBuilder.DropIndex(
                name: "ix_tasks_tenant_id",
                table: "tasks");

            migrationBuilder.DropIndex(
                name: "ix_task_comments_tenant_id",
                table: "task_comments");

            migrationBuilder.DropIndex(
                name: "ix_task_activities_tenant_id",
                table: "task_activities");

            migrationBuilder.DropIndex(
                name: "ix_salary_structures_tenant_id",
                table: "salary_structures");

            migrationBuilder.DropIndex(
                name: "ix_review_cycles_tenant_id",
                table: "review_cycles");

            migrationBuilder.DropIndex(
                name: "ix_review_cycles_tenant_id_name",
                table: "review_cycles");

            migrationBuilder.DropIndex(
                name: "ix_projects_tenant_id",
                table: "projects");

            migrationBuilder.DropIndex(
                name: "ix_projects_tenant_id_code",
                table: "projects");

            migrationBuilder.DropIndex(
                name: "ix_project_assignments_tenant_id",
                table: "project_assignments");

            migrationBuilder.DropIndex(
                name: "ix_person_documents_tenant_id",
                table: "person_documents");

            migrationBuilder.DropIndex(
                name: "ix_performance_reviews_tenant_id",
                table: "performance_reviews");

            migrationBuilder.DropIndex(
                name: "ix_payslips_tenant_id",
                table: "payslips");

            migrationBuilder.DropIndex(
                name: "ix_payroll_runs_tenant_id",
                table: "payroll_runs");

            migrationBuilder.DropIndex(
                name: "ux_payroll_runs_period_active",
                table: "payroll_runs");

            migrationBuilder.DropIndex(
                name: "ix_onboarding_tasks_tenant_id",
                table: "onboarding_tasks");

            migrationBuilder.DropIndex(
                name: "ix_onboarding_checklists_tenant_id",
                table: "onboarding_checklists");

            migrationBuilder.DropIndex(
                name: "ix_offers_tenant_id",
                table: "offers");

            migrationBuilder.DropIndex(
                name: "ix_notifications_tenant_id",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "ix_notification_preferences_tenant_id",
                table: "notification_preferences");

            migrationBuilder.DropIndex(
                name: "ix_leave_types_tenant_id",
                table: "leave_types");

            migrationBuilder.DropIndex(
                name: "ix_leave_types_tenant_id_name",
                table: "leave_types");

            migrationBuilder.DropIndex(
                name: "ix_leave_requests_tenant_id",
                table: "leave_requests");

            migrationBuilder.DropIndex(
                name: "ix_leave_balances_tenant_id",
                table: "leave_balances");

            migrationBuilder.DropIndex(
                name: "ix_job_openings_tenant_id",
                table: "job_openings");

            migrationBuilder.DropIndex(
                name: "ix_job_applications_tenant_id",
                table: "job_applications");

            migrationBuilder.DropIndex(
                name: "ix_interviews_tenant_id",
                table: "interviews");

            migrationBuilder.DropIndex(
                name: "ix_holidays_tenant_id",
                table: "holidays");

            migrationBuilder.DropIndex(
                name: "ix_holidays_tenant_id_date",
                table: "holidays");

            migrationBuilder.DropIndex(
                name: "ix_goals_tenant_id",
                table: "goals");

            migrationBuilder.DropIndex(
                name: "ix_expenses_tenant_id",
                table: "expenses");

            migrationBuilder.DropIndex(
                name: "ix_expense_idempotency_keys_tenant_id",
                table: "expense_idempotency_keys");

            migrationBuilder.DropIndex(
                name: "ix_expense_approval_events_tenant_id",
                table: "expense_approval_events");

            migrationBuilder.DropIndex(
                name: "ix_employees_tenant_id",
                table: "employees");

            migrationBuilder.DropIndex(
                name: "ix_employees_tenant_id_code",
                table: "employees");

            migrationBuilder.DropIndex(
                name: "ix_employees_tenant_id_email",
                table: "employees");

            migrationBuilder.DropIndex(
                name: "ix_designations_tenant_id",
                table: "designations");

            migrationBuilder.DropIndex(
                name: "ix_designations_tenant_id_title",
                table: "designations");

            migrationBuilder.DropIndex(
                name: "ix_departments_tenant_id",
                table: "departments");

            migrationBuilder.DropIndex(
                name: "ix_departments_tenant_id_name",
                table: "departments");

            migrationBuilder.DropIndex(
                name: "ix_candidates_tenant_id",
                table: "candidates");

            migrationBuilder.DropIndex(
                name: "ix_candidates_tenant_id_email",
                table: "candidates");

            migrationBuilder.DropIndex(
                name: "ix_audit_logs_tenant_id",
                table: "audit_logs");

            migrationBuilder.DropIndex(
                name: "ix_attendance_corrections_tenant_id",
                table: "attendance_corrections");

            migrationBuilder.DropIndex(
                name: "ix_attendance_tenant_id",
                table: "attendance");

            migrationBuilder.DropIndex(
                name: "ix_assets_tenant_id",
                table: "assets");

            migrationBuilder.DropIndex(
                name: "ix_assets_tenant_id_tag",
                table: "assets");

            migrationBuilder.DropIndex(
                name: "ix_asset_assignments_tenant_id",
                table: "asset_assignments");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "timesheets");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "timesheet_entries");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "tasks");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "task_comments");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "task_activities");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "salary_structures");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "review_cycles");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "projects");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "project_assignments");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "person_documents");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "performance_reviews");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "payslips");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "payroll_runs");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "onboarding_tasks");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "onboarding_checklists");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "offers");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "notification_preferences");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "leave_types");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "leave_requests");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "leave_balances");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "job_openings");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "job_applications");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "interviews");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "holidays");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "goals");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "expense_idempotency_keys");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "expense_approval_events");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "designations");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "departments");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "audit_logs");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "attendance_corrections");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "attendance");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "asset_assignments");

            migrationBuilder.CreateIndex(
                name: "ix_review_cycles_name",
                table: "review_cycles",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_projects_code",
                table: "projects",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_payroll_runs_period_active",
                table: "payroll_runs",
                columns: new[] { "period_start", "period_end" },
                unique: true,
                filter: "[status] <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "ix_leave_types_name",
                table: "leave_types",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_holidays_date",
                table: "holidays",
                column: "date",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_employees_code",
                table: "employees",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_employees_email",
                table: "employees",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_designations_title",
                table: "designations",
                column: "title",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_departments_name",
                table: "departments",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_candidates_email",
                table: "candidates",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_assets_tag",
                table: "assets",
                column: "tag",
                unique: true);
        }
    }
}
