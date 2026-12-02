"use client";

import { useCallback } from "react";
import { api } from "@/lib/api";
import type { EmployeeDashboard, FinanceDashboard, HrDashboard, ManagerDashboard } from "@/lib/dashboards";
import { useQuery } from "@/lib/hooks";
import { BarList, Kpi, StackedColumns } from "./charts";
import { Card, ErrorAlert, Spinner, StatusBadge } from "./ui";

const money = (value: number, currency = "") =>
  `${currency ? `${currency} ` : ""}${value.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;

function Loader<T>({ query, children }: { query: ReturnType<typeof useQuery<T>>; children: (data: T) => React.ReactNode }) {
  if (query.loading && !query.data) return <Spinner />;
  if (query.error) return <ErrorAlert error={query.error} onRetry={query.reload} />;
  return query.data ? <>{children(query.data)}</> : null;
}

export function HrPanel() {
  const query = useQuery(useCallback(() => api.getJson<HrDashboard>("/api/dashboard/hr"), []));
  return (
    <Loader query={query}>
      {(d) => (
        <div className="space-y-6">
          <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <Kpi label="Total employees" value={d.totalEmployees} hint={`${d.activeEmployees} active`} />
            <Kpi label="New joiners (30 days)" value={d.newJoinersLast30Days} />
            <Kpi label="On leave today" value={d.employeesOnLeaveToday} />
            <Kpi label="Pending approvals" value={d.pendingApprovals.total} tone={d.pendingApprovals.total > 0 ? "warn" : "default"} hint={`${d.pendingApprovals.leave} leave · ${d.pendingApprovals.timesheets} timesheets · ${d.pendingApprovals.expenses} expenses`} />
            <Kpi label="Onboarding tasks pending" value={d.pendingOnboardingTasks ?? 0} />
            <Kpi label="Onboarding tasks overdue" value={d.overdueOnboardingTasks ?? 0} tone={(d.overdueOnboardingTasks ?? 0) > 0 ? "warn" : "default"} />
          </div>
          <div className="grid gap-6 lg:grid-cols-2">
            <Card title="Headcount by department">
              <BarList data={d.departmentDistribution.map((x) => ({ label: x.department, value: x.headcount }))} />
            </Card>
            <Card title="Attendance, last 14 days">
              <StackedColumns
                points={d.attendanceTrend.map((p) => ({ label: p.date, values: [p.present, p.remote, p.halfDay, p.absent] }))}
                series={[
                  { name: "Present", color: "#10b981" },
                  { name: "Remote", color: "#6366f1" },
                  { name: "Half day", color: "#f59e0b" },
                  { name: "Absent", color: "#ef4444" },
                ]}
              />
            </Card>
          </div>
        </div>
      )}
    </Loader>
  );
}

export function FinancePanel() {
  const query = useQuery(useCallback(() => api.getJson<FinanceDashboard>("/api/dashboard/finance"), []));
  return (
    <Loader query={query}>
      {(d) => (
        <div className="space-y-6">
          <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <Kpi label="Payroll approvals pending" value={d.pendingPayrollApprovals} tone={d.pendingPayrollApprovals > 0 ? "warn" : "default"} />
            <Kpi label="Expenses awaiting approval" value={d.expensesAwaitingApproval} tone={d.expensesAwaitingApproval > 0 ? "warn" : "default"} />
            <Kpi label="Latest run gross" value={d.latestRun ? money(d.latestRun.totalGross) : "—"} hint={d.latestRun ? `${d.latestRun.periodStart} to ${d.latestRun.periodEnd}` : "No payroll run yet"} />
            <Kpi label="Latest run net" value={d.latestRun ? money(d.latestRun.totalNet) : "—"} hint={d.latestRun ? `${d.latestRun.paidPayslips}/${d.latestRun.payslipCount} payslips paid` : undefined} />
          </div>
          <div className="grid gap-6 lg:grid-cols-2">
            <Card title="Latest payroll run">
              {d.latestRun ? (
                <div className="space-y-3 text-sm">
                  <StatusBadge status={d.latestRun.status} />
                  <BarList max={d.latestRun.payslipCount || 1} data={[{ label: "Payslips paid", value: d.latestRun.paidPayslips, display: `${d.latestRun.paidPayslips} of ${d.latestRun.payslipCount}` }]} />
                </div>
              ) : (
                <p className="text-sm text-slate-500">No payroll run yet.</p>
              )}
            </Card>
            <Card title="Expense reimbursements pending">
              <BarList data={d.expenseReimbursementsPending.map((x) => ({ label: `${x.currency} (${x.count})`, value: x.total, display: money(x.total, x.currency) }))} emptyMessage="Nothing pending." />
            </Card>
          </div>
        </div>
      )}
    </Loader>
  );
}

export function ManagerPanel({ managerId }: { managerId: string }) {
  const query = useQuery(useCallback(() => api.getJson<ManagerDashboard>(`/api/dashboard/manager/${managerId}`), [managerId]));
  return (
    <Loader query={query}>
      {(d) => (
        <div className="space-y-6">
          <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <Kpi label="Team members" value={d.teamMembers} />
            <Kpi label="Present today" value={d.attendanceToday.present + d.attendanceToday.remote} hint={`${d.attendanceToday.notRecorded} not recorded`} />
            <Kpi label="Pending approvals" value={d.pendingApprovals.total} tone={d.pendingApprovals.total > 0 ? "warn" : "default"} hint={`${d.pendingApprovals.leave} leave · ${d.pendingApprovals.timesheets} timesheets · ${d.pendingApprovals.expenses} expenses`} />
            <Kpi label="Task completion" value={`${d.taskCompletionPercent.toFixed(0)}%`} hint={`${d.completedTasks} of ${d.totalTasks} tasks`} />
          </div>
          <div className="grid gap-6 lg:grid-cols-2">
            <Card title="Team attendance today">
              <BarList
                data={[
                  { label: "Present", value: d.attendanceToday.present },
                  { label: "Remote", value: d.attendanceToday.remote },
                  { label: "Half day", value: d.attendanceToday.halfDay },
                  { label: "Absent", value: d.attendanceToday.absent },
                  { label: "Not recorded", value: d.attendanceToday.notRecorded },
                ]}
                max={Math.max(d.teamMembers, 1)}
              />
            </Card>
            <Card title="Project progress">
              <BarList max={100} emptyMessage="No projects." data={d.projects.map((p) => ({ label: `${p.code} — ${p.name}`, value: p.percentComplete, display: `${p.percentComplete.toFixed(0)}% (${p.doneTasks}/${p.totalTasks})` }))} />
            </Card>
          </div>
        </div>
      )}
    </Loader>
  );
}

export function EmployeePanel({ employeeId }: { employeeId: string }) {
  const query = useQuery(useCallback(() => api.getJson<EmployeeDashboard>(`/api/dashboard/employee/${employeeId}`), [employeeId]));
  return (
    <Loader query={query}>
      {(d) => (
        <div className="space-y-6">
          <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <Kpi label="Today" value={d.attendance?.status ?? "Not recorded"} />
            <Kpi label="Open tasks" value={d.openTaskCount} />
            <Kpi label="Timesheets" value={`${d.draftTimesheets} draft`} hint={`${d.submittedTimesheets} submitted`} />
            <Kpi label="Unread notifications" value={d.unreadNotifications} />
          </div>
          <div className="grid gap-6 lg:grid-cols-2">
            <Card title="Leave balances">
              <BarList
                emptyMessage="No leave balances."
                max={Math.max(...d.leaveBalances.map((b) => b.balance + b.used), 1)}
                data={d.leaveBalances.map((b) => ({ label: b.leaveType, value: b.balance, display: `${b.balance} left · ${b.used} used` }))}
              />
            </Card>
            <Card title="Latest payslip">
              {d.latestPayslip ? (
                <dl className="space-y-1 text-sm">
                  <div>{d.latestPayslip.periodStart} to {d.latestPayslip.periodEnd}</div>
                  <div><StatusBadge status={d.latestPayslip.status} /></div>
                  {d.latestPayslip.net !== null && <div className="text-lg font-semibold">{`Net ${money(d.latestPayslip.net)}`}</div>}
                </dl>
              ) : (
                <p className="text-sm text-slate-500">No payslip yet.</p>
              )}
            </Card>
            <Card title="Upcoming holidays">
              {!d.upcomingHolidays || d.upcomingHolidays.length === 0 ? (
                <p className="text-sm text-slate-500">No upcoming holidays.</p>
              ) : (
                <ul className="divide-y divide-slate-100 text-sm">
                  {d.upcomingHolidays.map((h) => (
                    <li key={`${h.date}-${h.name}`} className="flex justify-between gap-3 py-2">
                      <span>{h.name}{h.location ? ` (${h.location})` : ""}</span>
                      <span className="text-slate-500">{h.date}</span>
                    </li>
                  ))}
                </ul>
              )}
            </Card>
            <Card title="Open tasks" className="lg:col-span-2">
              {d.openTasks.length === 0 ? (
                <p className="text-sm text-slate-500">Nothing open.</p>
              ) : (
                <ul className="divide-y divide-slate-100 text-sm">
                  {d.openTasks.map((t) => (
                    <li key={t.id} className="flex items-center justify-between gap-3 py-2">
                      <span>{t.title}</span>
                      <span className="flex items-center gap-3 text-slate-500">
                        {t.dueDate && <span>due {t.dueDate}</span>}
                        <StatusBadge status={t.status} />
                      </span>
                    </li>
                  ))}
                </ul>
              )}
            </Card>
          </div>
        </div>
      )}
    </Loader>
  );
}
