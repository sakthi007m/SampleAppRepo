"use client";

import { useCallback, useState, type FormEvent } from "react";
import { useAuth } from "@/components/auth-provider";
import { DataTable, type Column } from "@/components/data-table";
import { useToast } from "@/components/toast";
import { Button, Card, EmptyState, ErrorAlert, Field, PageHeader, Spinner, StatusBadge, inputClass } from "@/components/ui";
import { api, type LeaveRequest, type LeaveType } from "@/lib/api";
import { isHrOrAdmin, isManagerOrAbove } from "@/lib/auth";
import { fullName, usePaged, useQuery } from "@/lib/hooks";

type Tab = "apply" | "balances" | "mine" | "approvals";

function daysBetween(start: string, end: string): number {
  return Math.round((Date.parse(end) - Date.parse(start)) / 86_400_000) + 1;
}

function ApplyForm({ employeeId, leaveTypes, onApplied }: { employeeId: string; leaveTypes: LeaveType[]; onApplied: () => void }) {
  const toast = useToast();
  const [form, setForm] = useState({ leaveTypeId: "", startDate: "", endDate: "", reason: "" });
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [saving, setSaving] = useState(false);
  const set = (key: keyof typeof form) => (value: string) => setForm((f) => ({ ...f, [key]: value }));

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const next: Record<string, string> = {};
    if (form.leaveTypeId === "") next.leaveTypeId = "Select a leave type.";
    if (form.startDate === "") next.startDate = "Start date is required.";
    if (form.endDate === "") next.endDate = "End date is required.";
    else if (form.startDate !== "" && form.endDate < form.startDate) next.endDate = "End date cannot be before the start date.";
    if (form.reason.length > 1000) next.reason = "Reason must be 1000 characters or fewer.";
    setErrors(next);
    if (Object.keys(next).length > 0) return;

    setSaving(true);
    try {
      await api.applyLeave({ employeeId, leaveTypeId: form.leaveTypeId, startDate: form.startDate, endDate: form.endDate, reason: form.reason.trim() || null });
      toast.success("Leave request submitted.");
      setForm({ leaveTypeId: "", startDate: "", endDate: "", reason: "" });
      onApplied();
    } catch (cause) {
      toast.error(cause);
    } finally {
      setSaving(false);
    }
  }

  return (
    <Card title="Apply for leave">
      <form onSubmit={onSubmit} noValidate className="grid max-w-2xl gap-4 sm:grid-cols-2">
        <Field label="Leave type" htmlFor="lv-type" error={errors.leaveTypeId}>
          <select id="lv-type" className={inputClass} value={form.leaveTypeId} onChange={(e) => set("leaveTypeId")(e.target.value)}>
            <option value="">Select a leave type…</option>
            {leaveTypes.map((t) => (
              <option key={t.id} value={t.id}>
                {t.name}
              </option>
            ))}
          </select>
        </Field>
        <div />
        <Field label="Start date" htmlFor="lv-start" error={errors.startDate}>
          <input id="lv-start" type="date" className={inputClass} value={form.startDate} onChange={(e) => set("startDate")(e.target.value)} />
        </Field>
        <Field label="End date" htmlFor="lv-end" error={errors.endDate}>
          <input id="lv-end" type="date" className={inputClass} value={form.endDate} onChange={(e) => set("endDate")(e.target.value)} />
        </Field>
        <div className="sm:col-span-2">
          <Field label="Reason (optional)" htmlFor="lv-reason" error={errors.reason}>
            <textarea id="lv-reason" rows={2} className={inputClass} value={form.reason} onChange={(e) => set("reason")(e.target.value)} />
          </Field>
        </div>
        <div className="flex items-center gap-4 sm:col-span-2">
          <Button type="submit" disabled={saving}>
            {saving ? "Submitting…" : "Submit request"}
          </Button>
          {form.startDate !== "" && form.endDate >= form.startDate && form.endDate !== "" && (
            <span className="text-sm text-slate-500">{daysBetween(form.startDate, form.endDate)} calendar day(s); holidays are excluded from the final count</span>
          )}
        </div>
      </form>
    </Card>
  );
}

function LeaveTypeForm({ onCreated }: { onCreated: () => void }) {
  const toast = useToast();
  const [name, setName] = useState("");
  const [days, setDays] = useState("20");
  const [isPaid, setIsPaid] = useState(true);
  const [saving, setSaving] = useState(false);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const daysNumber = Number(days);
    if (name.trim() === "") return toast.error(new Error("Leave type name is required."));
    if (!Number.isFinite(daysNumber) || daysNumber < 0) return toast.error(new Error("Default days must be zero or more."));
    setSaving(true);
    try {
      await api.createLeaveType({ name: name.trim(), defaultDaysPerYear: daysNumber, isPaid });
      toast.success("Leave type created.");
      setName("");
      onCreated();
    } catch (cause) {
      toast.error(cause);
    } finally {
      setSaving(false);
    }
  }

  return (
    <Card title="New leave type">
      <form onSubmit={onSubmit} noValidate className="grid max-w-2xl gap-4 sm:grid-cols-3">
        <Field label="Name" htmlFor="lt-name">
          <input id="lt-name" className={inputClass} value={name} onChange={(e) => setName(e.target.value)} />
        </Field>
        <Field label="Default days per year" htmlFor="lt-days">
          <input id="lt-days" inputMode="decimal" className={inputClass} value={days} onChange={(e) => setDays(e.target.value)} />
        </Field>
        <label className="flex items-center gap-2 pt-7 text-sm text-slate-700">
          <input type="checkbox" checked={isPaid} onChange={(e) => setIsPaid(e.target.checked)} /> Paid leave
        </label>
        <div className="sm:col-span-3">
          <Button type="submit" disabled={saving}>
            {saving ? "Creating…" : "Create leave type"}
          </Button>
        </div>
      </form>
    </Card>
  );
}

function Balances({ employeeId, leaveTypes }: { employeeId: string; leaveTypes: LeaveType[] }) {
  const [year, setYear] = useState(new Date().getFullYear());
  const fetcher = useCallback(() => api.listLeaveBalances(employeeId, year), [employeeId, year]);
  const query = useQuery(fetcher);
  const typeName = (id: string) => leaveTypes.find((t) => t.id === id)?.name ?? "—";
  const columns: Column<{ id: string; leaveTypeId: string; balance: number; used: number }>[] = [
    { key: "type", header: "Leave type", render: (b) => typeName(b.leaveTypeId), sortValue: (b) => typeName(b.leaveTypeId) },
    { key: "used", header: "Used", render: (b) => b.used, sortValue: (b) => b.used },
    { key: "balance", header: "Remaining", render: (b) => b.balance, sortValue: (b) => b.balance },
  ];
  return (
    <Card title="Leave balances">
      <div className="mb-4 max-w-40">
        <Field label="Year" htmlFor="lb-year">
          <input id="lb-year" type="number" className={inputClass} value={year} onChange={(e) => setYear(Number(e.target.value) || new Date().getFullYear())} />
        </Field>
      </div>
      <DataTable caption="Leave balances" columns={columns} rows={query.data} rowKey={(b) => b.id} loading={query.loading} error={query.error} onRetry={query.reload} emptyMessage="No balances for this year." />
    </Card>
  );
}

function RequestsTable({
  title,
  params,
  actorId,
  mode,
  leaveTypes,
}: {
  title: string;
  params: { employeeId?: string; status?: string };
  actorId: string;
  mode: "mine" | "approvals";
  leaveTypes: LeaveType[];
}) {
  const toast = useToast();
  const employees = useQuery(api.listEmployees);
  const [busyId, setBusyId] = useState<string | null>(null);
  const filterKey = `${params.employeeId ?? ""}|${params.status ?? ""}`;
  const load = useCallback((page: number, pageSize: number) => api.listLeaveRequests({ ...params, page, pageSize }), [params.employeeId, params.status]); // eslint-disable-line react-hooks/exhaustive-deps
  const list = usePaged(load, filterKey);

  async function act(request: LeaveRequest, action: "approve" | "reject" | "cancel") {
    setBusyId(request.id);
    try {
      if (action === "approve") await api.approveLeave(request.id, actorId);
      else if (action === "reject") await api.rejectLeave(request.id, actorId);
      else await api.cancelLeave(request.id, actorId);
      toast.success(`Request ${action === "approve" ? "approved" : action === "reject" ? "rejected" : "cancelled"}.`);
      list.reload();
    } catch (cause) {
      toast.error(cause);
    } finally {
      setBusyId(null);
    }
  }

  const employeeName = (id: string) => fullName(employees.data?.find((e) => e.id === id));
  const typeName = (id: string) => leaveTypes.find((t) => t.id === id)?.name ?? "—";
  const columns: Column<LeaveRequest>[] = [];
  if (mode === "approvals") columns.push({ key: "employee", header: "Employee", render: (r) => employeeName(r.employeeId), sortValue: (r) => employeeName(r.employeeId) });
  columns.push(
    { key: "type", header: "Type", render: (r) => typeName(r.leaveTypeId) },
    { key: "from", header: "From", render: (r) => r.startDate, sortValue: (r) => r.startDate },
    { key: "to", header: "To", render: (r) => r.endDate },
    { key: "days", header: "Days", render: (r) => r.days, sortValue: (r) => r.days },
    { key: "reason", header: "Reason", render: (r) => r.reason || "—" },
    { key: "status", header: "Status", render: (r) => <StatusBadge status={r.status} /> },
    {
      key: "actions",
      header: "Actions",
      render: (r) => (
        <div className="flex flex-wrap gap-2">
          {mode === "approvals" && (
            <>
              <Button disabled={busyId === r.id || r.status !== "Pending"} onClick={() => act(r, "approve")}>
                Approve
              </Button>
              <Button variant="danger" disabled={busyId === r.id || r.status !== "Pending"} onClick={() => act(r, "reject")}>
                Reject
              </Button>
            </>
          )}
          <Button variant="secondary" disabled={busyId === r.id || r.status === "Cancelled" || r.status === "Rejected"} onClick={() => act(r, "cancel")}>
            Cancel
          </Button>
        </div>
      ),
    },
  );

  return (
    <Card title={title}>
      <DataTable caption={title} columns={columns} rows={list.rows} rowKey={(r) => r.id} loading={list.loading} error={list.error} onRetry={list.reload} emptyMessage="No leave requests." paging={list.paging} />
    </Card>
  );
}

export default function LeavePage() {
  const { role, employeeId } = useAuth();
  const leaveTypes = useQuery(api.listLeaveTypes);
  const [tab, setTab] = useState<Tab>("apply");
  const [refresh, setRefresh] = useState(0);
  const tabs: { id: Tab; label: string }[] = [
    { id: "apply", label: "Apply" },
    { id: "balances", label: "Balances" },
    { id: "mine", label: "My requests" },
    ...(isManagerOrAbove(role) ? [{ id: "approvals" as Tab, label: "Approvals" }] : []),
  ];
  const types = leaveTypes.data ?? [];
  const pendingParams = { status: "Pending" };
  const mineParams = { employeeId: employeeId ?? undefined };

  return (
    <>
      <PageHeader title="Leave" />
      {leaveTypes.loading && <Spinner />}
      {leaveTypes.error && <ErrorAlert error={leaveTypes.error} onRetry={leaveTypes.reload} />}
      {!employeeId ? (
        <EmptyState message="Choose who you are acting as in the top bar to use leave features." />
      ) : (
        <>
          <div role="tablist" aria-label="Leave sections" className="mb-4 flex gap-1 border-b border-slate-200">
            {tabs.map((t) => (
              <button key={t.id} role="tab" aria-selected={tab === t.id} onClick={() => setTab(t.id)} className={`px-4 py-2 text-sm font-medium ${tab === t.id ? "border-b-2 border-indigo-600 text-indigo-600" : "text-slate-600 hover:text-slate-900"}`}>
                {t.label}
              </button>
            ))}
          </div>
          <div className="space-y-6">
            {tab === "apply" && (
              <>
                <ApplyForm employeeId={employeeId} leaveTypes={types} onApplied={() => setRefresh((n) => n + 1)} />
                {isHrOrAdmin(role) && <LeaveTypeForm onCreated={leaveTypes.reload} />}
              </>
            )}
            {tab === "balances" && <Balances key={refresh} employeeId={employeeId} leaveTypes={types} />}
            {tab === "mine" && <RequestsTable key={refresh} title="My requests" params={mineParams} actorId={employeeId} mode="mine" leaveTypes={types} />}
            {tab === "approvals" && <RequestsTable key={refresh} title="Pending approvals" params={pendingParams} actorId={employeeId} mode="approvals" leaveTypes={types} />}
          </div>
        </>
      )}
    </>
  );
}
