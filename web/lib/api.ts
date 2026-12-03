import { authHeaders, clearSession } from "./auth";

export type EmployeeStatus = "Active" | "OnLeave" | "Terminated";
export type ProjectStatus = "Planned" | "Active" | "OnHold" | "Completed" | "Cancelled";
export type TimesheetStatus = "Draft" | "Submitted" | "Approved" | "Rejected";

export interface Department {
  id: string;
  name: string | null;
  description: string | null;
}
export interface Designation {
  id: string;
  title: string | null;
  level: number;
}
export interface Employee {
  id: string;
  code: string | null;
  firstName: string | null;
  lastName: string | null;
  email: string | null;
  hireDate: string;
  status: EmployeeStatus;
  departmentId: string;
  designationId: string;
  managerId: string | null;
  phone?: string | null;
  dateOfBirth?: string | null;
  terminationDate?: string | null;
  version?: string | null;
}
export interface Project {
  id: string;
  code: string | null;
  name: string | null;
  startDate: string;
  endDate: string | null;
  status: ProjectStatus;
  managerId: string;
  budget: number;
}
export interface ProjectAssignment {
  id: string;
  projectId: string;
  employeeId: string;
  role: string | null;
  allocationPercent: number;
  startDate: string;
  endDate: string | null;
}
export interface TimesheetEntry {
  id: string;
  timesheetId: string;
  projectId: string;
  taskId: string | null;
  workDate: string;
  hours: number;
  notes: string | null;
}
export interface Timesheet {
  id: string;
  employeeId: string;
  weekStartDate: string;
  status: TimesheetStatus;
  submittedAt: string | null;
  approvedById: string | null;
  rejectedById: string | null;
  rejectionReason: string | null;
  entries: TimesheetEntry[] | null;
}
export interface TimesheetSummary {
  timesheetId: string;
  totalHours: number;
  hoursByProject: { projectId: string; hours: number }[] | null;
}

export interface CreateDepartmentInput {
  name: string;
  description?: string | null;
}
export interface CreateDesignationInput {
  title: string;
  level: number;
}
export interface CreateEmployeeInput {
  code: string;
  firstName: string;
  lastName: string;
  email: string;
  hireDate: string;
  departmentId: string;
  designationId: string;
  phone?: string | null;
  managerId?: string | null;
}
export interface CreateProjectInput {
  code: string;
  name: string;
  startDate: string;
  managerId: string;
  description?: string | null;
  budget?: number;
}
export interface CreateAssignmentInput {
  employeeId: string;
  startDate: string;
  allocationPercent?: number;
  role?: string | null;
  endDate?: string | null;
}
export interface EntryInput {
  projectId: string;
  workDate: string;
  hours: number;
  notes?: string | null;
}

export type LeaveRequestStatus = "Pending" | "Approved" | "Rejected" | "Cancelled";
export type PayrollRunStatus = "Draft" | "Processing" | "Completed" | "Cancelled";
export type PayslipStatus = "Draft" | "Issued" | "Paid";
export type AssetStatus = "Available" | "Assigned" | "InRepair" | "Retired";

export interface LeaveType {
  id: string;
  name: string;
  defaultDaysPerYear: number;
  isPaid: boolean;
}
export interface LeaveBalance {
  id: string;
  employeeId: string;
  leaveTypeId: string;
  year: number;
  balance: number;
  used: number;
}
export interface LeaveRequest {
  id: string;
  employeeId: string;
  leaveTypeId: string;
  startDate: string;
  endDate: string;
  days: number;
  reason: string | null;
  status: LeaveRequestStatus;
  reviewedById: string | null;
  reviewedAt: string | null;
  cancelledById: string | null;
  cancelledAt: string | null;
}
export interface PayrollRun {
  id: string;
  periodStart: string;
  periodEnd: string;
  status: PayrollRunStatus;
  totalGross: number;
  totalNet: number;
  processedAt: string | null;
  payslipCount: number;
}
export interface Payslip {
  id: string;
  payrollRunId: string;
  employeeId: string;
  gross: number;
  deductions: number;
  tax: number;
  net: number;
  status: PayslipStatus;
}
export interface Asset {
  id: string;
  tag: string;
  name: string;
  category: string | null;
  serialNumber: string | null;
  purchaseDate: string | null;
  purchaseCost: number;
  status: AssetStatus;
  version?: string | null;
}
export interface AssetAssignment {
  id: string;
  assetId: string;
  employeeId: string;
  assignedAt: string;
  returnedAt: string | null;
  notes: string | null;
}
export interface AuditLog {
  id: string;
  actorId: string | null;
  entityName: string;
  entityId: string;
  action: string;
  oldValues: string | null;
  newValues: string | null;
  createdAt: string;
}

export interface Holiday {
  id: string;
  date: string;
  name: string;
  location: string | null;
}

export type ReportSourceModule = "Employees" | "Attendance" | "Leave" | "Expenses" | "Payroll" | "Performance";

export interface ReportFilterValue {
  field: string;
  value: string;
}

export interface ReportDefinition {
  id: string;
  name: string;
  sourceModule: ReportSourceModule;
  fields: string[];
  filters: ReportFilterValue[];
}

export interface OrgChartNode {
  id: string;
  code: string;
  fullName: string;
  directReports: OrgChartNode[];
}

export interface UpdateEmployeeInput {
  firstName: string;
  lastName: string;
  email: string;
  hireDate: string;
  departmentId: string;
  designationId: string;
  phone?: string | null;
  dateOfBirth?: string | null;
  managerId?: string | null;
}
export interface UpdateProjectInput {
  name: string;
  startDate: string;
  managerId: string;
  description?: string | null;
  endDate?: string | null;
  budget: number;
  status: ProjectStatus;
}
export interface AssetInput {
  name: string;
  category?: string | null;
  serialNumber?: string | null;
  purchaseDate?: string | null;
  purchaseCost: number;
}

interface ProblemDetails {
  title?: string | null;
  detail?: string | null;
  status?: number | null;
  errors?: Record<string, string[]>;
}

/** Error carrying the RFC 7807 fields returned by the API. */
export class ApiError extends Error {
  readonly status: number;
  readonly title: string;
  readonly detail: string | null;
  readonly fieldErrors: string[];

  constructor(status: number, title: string, detail: string | null, fieldErrors: string[] = []) {
    super(detail ? `${title}: ${detail}` : title);
    this.name = "ApiError";
    this.status = status;
    this.title = title;
    this.detail = detail;
    this.fieldErrors = fieldErrors;
  }
}

const PRECONDITION_FAILED_DETAIL =
  "This record was changed by someone else since you opened it. Reload to see the latest version, then re-apply your edits.";

async function toApiError(response: Response, method: string, path: string): Promise<ApiError> {
  let problem: ProblemDetails | null = null;
  try {
    problem = (await response.json()) as ProblemDetails;
  } catch {
    problem = null;
  }
  if (response.status === 412) return new ApiError(412, "Changed by someone else", PRECONDITION_FAILED_DETAIL);
  if (response.status === 403) {
    return new ApiError(403, problem?.title ?? "Not allowed", problem?.detail ?? "Your role does not permit this action.");
  }
  const title = problem?.title ?? `${method} ${path} failed (${response.status})`;
  const fieldErrors = problem?.errors ? Object.values(problem.errors).flat() : [];
  return new ApiError(response.status, title, problem?.detail ?? null, fieldErrors);
}

interface RequestOptions {
  body?: unknown;
  headers?: Record<string, string>;
  /** Do not clear the session and redirect on 401 (used by the login call). */
  skipAuthRedirect?: boolean;
}

async function send(method: string, path: string, options: RequestOptions = {}): Promise<Response> {
  const headers: Record<string, string> = { ...authHeaders(), ...options.headers };
  if (options.body !== undefined) headers["Content-Type"] = "application/json";

  let response: Response;
  try {
    response = await fetch(path, {
      method,
      headers,
      body: options.body === undefined ? undefined : JSON.stringify(options.body),
      cache: "no-store",
    });
  } catch (cause) {
    const reason = cause instanceof Error ? cause.message : "unknown network error";
    throw new ApiError(0, "Cannot reach the PeopleHub API", reason);
  }
  if (response.status === 401 && !options.skipAuthRedirect && headers.Authorization) {
    clearSession();
    if (typeof window !== "undefined" && window.location.pathname !== "/login") window.location.assign("/login");
  }
  if (!response.ok) throw await toApiError(response, method, path);
  return response;
}

async function request<T>(method: string, path: string, body?: unknown, options: RequestOptions = {}): Promise<T> {
  const response = await send(method, path, { ...options, body });
  if (response.status === 204) return undefined as T;
  return (await response.json()) as T;
}

export interface Paged<T> {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
}

/** Accepts either a plain array or a paged envelope, so list endpoints work in both shapes. */
export function toArray<T>(value: T[] | Paged<T>): T[] {
  return Array.isArray(value) ? value : value.items;
}

export function toQuery(params: Record<string, string | number | null | undefined>): string {
  const query = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== null && value !== "") query.set(key, String(value));
  }
  const text = query.toString();
  return text ? `?${text}` : "";
}

async function listPaged<T>(path: string, params: Record<string, string | number | null | undefined>): Promise<Paged<T>> {
  const result = await request<T[] | Paged<T>>("GET", `${path}${toQuery(params)}`);
  if (Array.isArray(result)) return { items: result, total: result.length, page: 1, pageSize: result.length };
  return result;
}

/** Message suitable for a toast or inline alert. */
export function describeError(error: unknown): { title: string; detail: string | null } {
  if (error instanceof ApiError) {
    const detail = error.detail ?? (error.fieldErrors.length > 0 ? error.fieldErrors.join(" ") : null);
    return { title: error.title, detail };
  }
  if (error instanceof Error) return { title: "Unexpected error", detail: error.message };
  return { title: "Unexpected error", detail: null };
}

export const api = {
  listDepartments: () => request<Department[] | Paged<Department>>("GET", "/api/departments").then(toArray),
  createDepartment: (input: CreateDepartmentInput) => request<Department>("POST", "/api/departments", input),

  listDesignations: () => request<Designation[] | Paged<Designation>>("GET", "/api/designations").then(toArray),
  createDesignation: (input: CreateDesignationInput) => request<Designation>("POST", "/api/designations", input),

  listEmployees: () => request<Employee[] | Paged<Employee>>("GET", "/api/employees").then(toArray),
  getEmployee: (id: string) => request<Employee>("GET", `/api/employees/${id}`),
  createEmployee: (input: CreateEmployeeInput) => request<Employee>("POST", "/api/employees", input),

  listProjects: () => request<Project[] | Paged<Project>>("GET", "/api/projects").then(toArray),
  createProject: (input: CreateProjectInput) => request<Project>("POST", "/api/projects", input),
  assignEmployee: (projectId: string, input: CreateAssignmentInput) =>
    request<ProjectAssignment>("POST", `/api/projects/${projectId}/assignments`, input),

  getOrCreateDraft: (employeeId: string, weekStart: string) =>
    request<Timesheet>("POST", "/api/timesheets/draft", { employeeId, weekStart }),
  getTimesheet: (id: string) => request<Timesheet>("GET", `/api/timesheets/${id}`),
  getTimesheetSummary: (id: string) => request<TimesheetSummary>("GET", `/api/timesheets/${id}/summary`),
  saveEntry: (id: string, input: EntryInput) =>
    request<TimesheetEntry>("PUT", `/api/timesheets/${id}/entries`, input),
  deleteEntry: (id: string, entryId: string) =>
    request<void>("DELETE", `/api/timesheets/${id}/entries/${entryId}`),
  submitTimesheet: (id: string) => request<Timesheet>("POST", `/api/timesheets/${id}/submit`),
  approveTimesheet: (id: string, approverId: string) =>
    request<Timesheet>("POST", `/api/timesheets/${id}/approve`, { approverId }),
  rejectTimesheet: (id: string, approverId: string, reason: string) =>
    request<Timesheet>("POST", `/api/timesheets/${id}/reject`, { approverId, reason }),

  searchEmployees: (params: { search?: string; departmentId?: string; status?: string; page: number; pageSize: number }) =>
    listPaged<Employee>("/api/employees", params),
  /** Returns the employee plus the ETag header to send back as If-Match. */
  getEmployeeWithEtag: async (id: string): Promise<{ employee: Employee; etag: string | null }> => {
    const response = await send("GET", `/api/employees/${id}`);
    return { employee: (await response.json()) as Employee, etag: response.headers.get("ETag") };
  },
  updateEmployee: (id: string, input: UpdateEmployeeInput, etag: string | null) =>
    request<Employee>("PUT", `/api/employees/${id}`, input, { headers: etag ? { "If-Match": etag } : undefined }),
  employeeAction: (id: string, action: "deactivate" | "activate" | "terminate", etag: string | null) =>
    request<Employee>("POST", `/api/employees/${id}/${action}`, action === "terminate" ? {} : undefined, {
      headers: etag ? { "If-Match": etag } : undefined,
    }),

  updateDepartment: (id: string, input: CreateDepartmentInput) => request<Department>("PUT", `/api/departments/${id}`, input),
  deleteDepartment: (id: string) => request<void>("DELETE", `/api/departments/${id}`),
  updateDesignation: (id: string, input: CreateDesignationInput) => request<Designation>("PUT", `/api/designations/${id}`, input),
  deleteDesignation: (id: string) => request<void>("DELETE", `/api/designations/${id}`),

  getProject: (id: string) => request<Project>("GET", `/api/projects/${id}`),
  updateProject: (id: string, input: UpdateProjectInput) => request<Project>("PUT", `/api/projects/${id}`, input),
  listAssignments: (projectId: string, page: number, pageSize: number) =>
    listPaged<ProjectAssignment>(`/api/projects/${projectId}/assignments`, { page, pageSize }),
  removeAssignment: (projectId: string, assignmentId: string) =>
    request<void>("DELETE", `/api/projects/${projectId}/assignments/${assignmentId}`),

  listLeaveTypes: () => listPaged<LeaveType>("/api/leave-types", { page: 1, pageSize: 100 }).then((r) => r.items),
  createLeaveType: (input: { name: string; defaultDaysPerYear: number; isPaid: boolean }) =>
    request<LeaveType>("POST", "/api/leave-types", input),
  listLeaveBalances: (employeeId: string, year?: number) =>
    listPaged<LeaveBalance>(`/api/employees/${employeeId}/leave-balances`, { year, page: 1, pageSize: 100 }).then((r) => r.items),
  listLeaveRequests: (params: { employeeId?: string; status?: string; page: number; pageSize: number }) =>
    listPaged<LeaveRequest>("/api/leave-requests", params),
  applyLeave: (input: { employeeId: string; leaveTypeId: string; startDate: string; endDate: string; reason?: string | null }) =>
    request<LeaveRequest>("POST", "/api/leave-requests", input),
  approveLeave: (id: string, approverId: string) => request<LeaveRequest>("POST", `/api/leave-requests/${id}/approve`, { approverId }),
  rejectLeave: (id: string, reviewerId: string) => request<LeaveRequest>("POST", `/api/leave-requests/${id}/reject`, { reviewerId }),
  cancelLeave: (id: string, cancelledById: string) =>
    request<LeaveRequest>("POST", `/api/leave-requests/${id}/cancel`, { cancelledById }),

  listPayrollRuns: (params: { year?: number; status?: string; page: number; pageSize: number }) =>
    listPaged<PayrollRun>("/api/payroll/runs", params),
  runPayroll: (year: number, month: number) => request<PayrollRun>("POST", "/api/payroll/runs", { year, month }),
  listPayslips: (runId: string, page: number, pageSize: number) =>
    listPaged<Payslip>(`/api/payroll/runs/${runId}/payslips`, { page, pageSize }),

  listAssets: (params: { search?: string; status?: string; category?: string; page: number; pageSize: number }) =>
    listPaged<Asset>("/api/assets", params),
  getAssetWithEtag: async (id: string): Promise<{ asset: Asset; etag: string | null }> => {
    const response = await send("GET", `/api/assets/${id}`);
    return { asset: (await response.json()) as Asset, etag: response.headers.get("ETag") };
  },
  createAsset: (input: AssetInput & { tag: string }) => request<Asset>("POST", "/api/assets", input),
  updateAsset: (id: string, input: AssetInput & { status: AssetStatus }, etag: string | null) =>
    request<Asset>("PUT", `/api/assets/${id}`, input, { headers: etag ? { "If-Match": etag } : undefined }),
  assignAsset: (id: string, employeeId: string, notes: string | null) =>
    request<AssetAssignment>("POST", `/api/assets/${id}/assign`, { employeeId, notes }),
  returnAsset: (id: string) => request<AssetAssignment>("POST", `/api/assets/${id}/return`),
  listAssetAssignments: (id: string, page: number, pageSize: number) =>
    listPaged<AssetAssignment>(`/api/assets/${id}/assignments`, { page, pageSize }),

  listHolidays: (year?: number) => request<Holiday[]>("GET", `/api/holidays${year ? `?year=${year}` : ""}`),
  createHoliday: (input: { date: string; name: string; location?: string | null }) => request<Holiday>("POST", "/api/holidays", input),
  updateHoliday: (id: string, input: { date: string; name: string; location?: string | null }) => request<Holiday>("PUT", `/api/holidays/${id}`, input),
  deleteHoliday: (id: string) => request<void>("DELETE", `/api/holidays/${id}`),

  listAuditLogs: (params: Record<string, string | number | undefined>) => listPaged<AuditLog>("/api/audit-logs", params),

  login: (tenantSlug: string, email: string, password: string) =>
    request<{ accessToken: string; tokenType: string; expiresAt: string; role: string; tenantId: string }>(
      "POST", "/api/auth/login", { tenantSlug, email, password }, { skipAuthRedirect: true }),
  me: () =>
    request<{
      userId: string; tenantId: string; roleId: string; role: string; employeeId: string | null; permissions: string[];
    }>("GET", "/api/me"),
  listPermissions: () => request<{ code: string; description: string | null }[]>("GET", "/api/permissions"),
  listRoles: (tenantId: string) =>
    request<{ id: string; name: string; isSystemRole: boolean; permissionCodes: string[] }[]>(
      "GET", `/api/tenants/${tenantId}/roles`),
  createRole: (tenantId: string, input: { name: string; permissionCodes: string[] }) =>
    request<{ id: string; name: string; isSystemRole: boolean; permissionCodes: string[] }>(
      "POST", `/api/tenants/${tenantId}/roles`, input),
  updateRole: (tenantId: string, roleId: string, input: { name?: string | null; permissionCodes: string[] }) =>
    request<{ id: string; name: string; isSystemRole: boolean; permissionCodes: string[] }>(
      "PUT", `/api/tenants/${tenantId}/roles/${roleId}`, input),
  deleteRole: (tenantId: string, roleId: string) => request<void>("DELETE", `/api/tenants/${tenantId}/roles/${roleId}`),
  updateUserRole: (tenantId: string, userId: string, roleId: string) =>
    request<{ id: string; email: string; roleName: string; employeeId: string | null; isActive: boolean }>(
      "PATCH", `/api/tenants/${tenantId}/users/${userId}/role`, { roleId }),
  createTenant: (input: { tenantName: string; tenantSlug: string; adminEmail: string; adminPassword: string }) =>
    request<{ tenantId: string; tenantSlug: string; adminUserId: string }>(
      "POST", "/api/tenants", input, { skipAuthRedirect: true }),
  createTenantUser: (
    tenantId: string,
    input: { email: string; password: string; roleName: string; employeeId?: string | null },
  ) =>
    request<{ id: string; email: string; roleName: string; employeeId: string | null; isActive: boolean }>(
      "POST", `/api/tenants/${tenantId}/users`, input),
  /** Auth is disabled when the login route answers 404; 400 (missing credentials) means it is enabled. */
  probeAuthEnabled: async (): Promise<boolean> => {
    try {
      const response = await fetch("/api/auth/login", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({}),
      });
      return response.status !== 404;
    } catch {
      return false;
    }
  },
  getJson: <T>(path: string) => request<T>("GET", path),

  getReportFieldCatalog: () => request<Record<ReportSourceModule, string[]>>("GET", "/api/reports/fields"),
  listReports: () => request<ReportDefinition[]>("GET", "/api/reports"),
  createReport: (input: {
    name: string;
    sourceModule: ReportSourceModule;
    fields: string[];
    filters?: { field: string; value: string }[];
  }) => request<ReportDefinition>("POST", "/api/reports", input),
  deleteReport: (id: string) => request<void>("DELETE", `/api/reports/${id}`),
  reportExportUrl: (id: string, format: "csv" | "xlsx") => `/api/reports/${id}/export?format=${format}`,

  getOrgChart: () => request<OrgChartNode[]>("GET", "/api/org-chart"),
};
