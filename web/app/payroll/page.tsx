"use client";

import { useCallback, useState, type FormEvent } from "react";
import { useAuth } from "@/components/auth-provider";
import { DataTable, type Column } from "@/components/data-table";
import { useToast } from "@/components/toast";
import { Button, Card, EmptyState, Field, PageHeader, StatusBadge, inputClass } from "@/components/ui";
import { api, type PayrollRun, type Payslip } from "@/lib/api";
import { isHrOrAdmin } from "@/lib/auth";
import { fullName, usePaged, useQuery } from "@/lib/hooks";

const money = (value: number) => value.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 });

function Payslips({ run }: { run: PayrollRun }) {
  const employees = useQuery(api.listEmployees);
  const load = useCallback((page: number, pageSize: number) => api.listPayslips(run.id, page, pageSize), [run.id]);
  const list = usePaged(load, run.id);
  const name = (id: string) => fullName(employees.data?.find((e) => e.id === id));
  const columns: Column<Payslip>[] = [
    { key: "employee", header: "Employee", render: (p) => name(p.employeeId), sortValue: (p) => name(p.employeeId) },
    { key: "gross", header: "Gross", render: (p) => money(p.gross), sortValue: (p) => p.gross },
    { key: "deductions", header: "Deductions", render: (p) => money(p.deductions), sortValue: (p) => p.deductions },
    { key: "tax", header: "Tax", render: (p) => money(p.tax), sortValue: (p) => p.tax },
    { key: "net", header: "Net", render: (p) => money(p.net), sortValue: (p) => p.net },
    { key: "status", header: "Status", render: (p) => <StatusBadge status={p.status} /> },
  ];
  return (
    <Card title={`Payslips ${run.periodStart} → ${run.periodEnd}`}>
      <DataTable caption="Payslips" columns={columns} rows={list.rows} rowKey={(p) => p.id} loading={list.loading} error={list.error} onRetry={list.reload} emptyMessage="This run has no payslips." paging={list.paging} />
    </Card>
  );
}

export default function PayrollPage() {
  const { role } = useAuth();
  const toast = useToast();
  const now = new Date();
  const [year, setYear] = useState(String(now.getFullYear()));
  const [month, setMonth] = useState(String(now.getMonth() + 1));
  const [running, setRunning] = useState(false);
  const [selected, setSelected] = useState<PayrollRun | null>(null);
  const load = useCallback((page: number, pageSize: number) => api.listPayrollRuns({ page, pageSize }), []);
  const runs = usePaged(load, "all");

  if (!isHrOrAdmin(role)) {
    return (
      <>
        <PageHeader title="Payroll" />
        <EmptyState message="Payroll is available to HR and Admin users only." />
      </>
    );
  }

  async function onRun(event: FormEvent) {
    event.preventDefault();
    const y = Number(year);
    const m = Number(month);
    if (!Number.isInteger(y) || y < 2000 || y > 2100) return toast.error(new Error("Enter a year between 2000 and 2100."));
    if (!Number.isInteger(m) || m < 1 || m > 12) return toast.error(new Error("Month must be between 1 and 12."));
    setRunning(true);
    try {
      const run = await api.runPayroll(y, m);
      toast.success(`Payroll run created for ${run.periodStart} → ${run.periodEnd}.`);
      setSelected(run);
      runs.reload();
    } catch (cause) {
      toast.error(cause);
    } finally {
      setRunning(false);
    }
  }

  const columns: Column<PayrollRun>[] = [
    { key: "period", header: "Period", render: (r) => `${r.periodStart} → ${r.periodEnd}`, sortValue: (r) => r.periodStart },
    { key: "status", header: "Status", render: (r) => <StatusBadge status={r.status} /> },
    { key: "count", header: "Payslips", render: (r) => r.payslipCount, sortValue: (r) => r.payslipCount },
    { key: "gross", header: "Total gross", render: (r) => money(r.totalGross), sortValue: (r) => r.totalGross },
    { key: "net", header: "Total net", render: (r) => money(r.totalNet), sortValue: (r) => r.totalNet },
    {
      key: "view",
      header: "",
      render: (r) => (
        <Button variant="secondary" onClick={() => setSelected(r)} aria-label={`View payslips for ${r.periodStart}`}>
          Payslips
        </Button>
      ),
    },
  ];

  return (
    <>
      <PageHeader title="Payroll" />
      <div className="space-y-6">
        <Card title="Run payroll">
          <form onSubmit={onRun} noValidate className="flex flex-wrap items-end gap-4">
            <Field label="Year" htmlFor="pr-year">
              <input id="pr-year" type="number" className={`${inputClass} w-28`} value={year} onChange={(e) => setYear(e.target.value)} />
            </Field>
            <Field label="Month (1-12)" htmlFor="pr-month">
              <input id="pr-month" type="number" min={1} max={12} className={`${inputClass} w-28`} value={month} onChange={(e) => setMonth(e.target.value)} />
            </Field>
            <Button type="submit" disabled={running}>
              {running ? "Running…" : "Run payroll"}
            </Button>
          </form>
        </Card>
        <Card title="Payroll runs">
          <DataTable caption="Payroll runs" columns={columns} rows={runs.rows} rowKey={(r) => r.id} loading={runs.loading} error={runs.error} onRetry={runs.reload} emptyMessage="No payroll runs yet." paging={runs.paging} />
        </Card>
        {selected && <Payslips run={selected} />}
      </div>
    </>
  );
}
