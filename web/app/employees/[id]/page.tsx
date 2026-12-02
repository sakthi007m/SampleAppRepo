"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useCallback, useState, type FormEvent } from "react";
import { useAuth } from "@/components/auth-provider";
import { ConfirmDialog } from "@/components/confirm-dialog";
import { useToast } from "@/components/toast";
import { Button, Card, ErrorAlert, Field, PageHeader, Spinner, StatusBadge, inputClass } from "@/components/ui";
import { ApiError, api, type Employee } from "@/lib/api";
import { isHrOrAdmin } from "@/lib/auth";
import { fullName, useQuery } from "@/lib/hooks";

interface Loaded {
  employee: Employee;
  etag: string | null;
}

function EditForm({ loaded, onSaved, onStale }: { loaded: Loaded; onSaved: () => void; onStale: () => void }) {
  const toast = useToast();
  const departments = useQuery(api.listDepartments);
  const designations = useQuery(api.listDesignations);
  const employees = useQuery(api.listEmployees);
  const e = loaded.employee;
  const [form, setForm] = useState({
    firstName: e.firstName ?? "",
    lastName: e.lastName ?? "",
    email: e.email ?? "",
    hireDate: e.hireDate,
    departmentId: e.departmentId,
    designationId: e.designationId,
    phone: e.phone ?? "",
    dateOfBirth: e.dateOfBirth ?? "",
    managerId: e.managerId ?? "",
  });
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [saving, setSaving] = useState(false);
  const set = (key: keyof typeof form) => (value: string) => setForm((f) => ({ ...f, [key]: value }));

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const next: Record<string, string> = {};
    if (form.firstName.trim() === "") next.firstName = "First name is required.";
    if (form.lastName.trim() === "") next.lastName = "Last name is required.";
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(form.email.trim())) next.email = "Enter a valid email address.";
    if (form.hireDate === "") next.hireDate = "Hire date is required.";
    if (form.managerId === e.id) next.managerId = "An employee cannot be their own manager.";
    setErrors(next);
    if (Object.keys(next).length > 0) return;

    setSaving(true);
    try {
      await api.updateEmployee(
        e.id,
        {
          firstName: form.firstName.trim(),
          lastName: form.lastName.trim(),
          email: form.email.trim(),
          hireDate: form.hireDate,
          departmentId: form.departmentId,
          designationId: form.designationId,
          phone: form.phone.trim() || null,
          dateOfBirth: form.dateOfBirth || null,
          managerId: form.managerId || null,
        },
        loaded.etag,
      );
      toast.success("Employee updated.");
      onSaved();
    } catch (cause) {
      toast.error(cause);
      if (cause instanceof ApiError && cause.status === 412) onStale();
    } finally {
      setSaving(false);
    }
  }

  const text = (id: string, label: string, key: keyof typeof form, type = "text") => (
    <Field label={label} htmlFor={id} error={errors[key]}>
      <input id={id} type={type} className={inputClass} value={form[key]} onChange={(ev) => set(key)(ev.target.value)} aria-invalid={!!errors[key]} aria-describedby={errors[key] ? `${id}-error` : undefined} />
    </Field>
  );

  return (
    <form onSubmit={onSubmit} noValidate className="grid gap-4 sm:grid-cols-2">
      {text("ed-first", "First name", "firstName")}
      {text("ed-last", "Last name", "lastName")}
      {text("ed-email", "Email", "email", "email")}
      {text("ed-phone", "Phone", "phone")}
      {text("ed-hire", "Hire date", "hireDate", "date")}
      {text("ed-dob", "Date of birth", "dateOfBirth", "date")}
      <Field label="Department" htmlFor="ed-dept">
        <select id="ed-dept" className={inputClass} value={form.departmentId} onChange={(ev) => set("departmentId")(ev.target.value)}>
          {departments.data?.map((d) => (
            <option key={d.id} value={d.id}>
              {d.name}
            </option>
          ))}
        </select>
      </Field>
      <Field label="Designation" htmlFor="ed-desig">
        <select id="ed-desig" className={inputClass} value={form.designationId} onChange={(ev) => set("designationId")(ev.target.value)}>
          {designations.data?.map((d) => (
            <option key={d.id} value={d.id}>
              {d.title}
            </option>
          ))}
        </select>
      </Field>
      <Field label="Manager" htmlFor="ed-manager" error={errors.managerId}>
        <select id="ed-manager" className={inputClass} value={form.managerId} onChange={(ev) => set("managerId")(ev.target.value)}>
          <option value="">No manager</option>
          {employees.data
            ?.filter((m) => m.id !== e.id)
            .map((m) => (
              <option key={m.id} value={m.id}>
                {fullName(m)} ({m.code})
              </option>
            ))}
        </select>
      </Field>
      <div className="sm:col-span-2">
        <Button type="submit" disabled={saving}>
          {saving ? "Saving…" : "Save changes"}
        </Button>
      </div>
    </form>
  );
}

export default function EmployeeDetailPage() {
  const { id } = useParams<{ id: string }>();
  const { role } = useAuth();
  const toast = useToast();
  const canEdit = isHrOrAdmin(role);
  const fetchEmployee = useCallback(() => api.getEmployeeWithEtag(id), [id]);
  const query = useQuery(fetchEmployee);
  const departments = useQuery(api.listDepartments);
  const designations = useQuery(api.listDesignations);
  const employees = useQuery(api.listEmployees);

  const [stale, setStale] = useState(false);
  const [confirmTerminate, setConfirmTerminate] = useState(false);
  const [busy, setBusy] = useState(false);

  const loaded = query.data;
  const e = loaded?.employee;

  async function runAction(action: "deactivate" | "activate" | "terminate", message: string) {
    if (!loaded) return;
    setBusy(true);
    try {
      await api.employeeAction(id, action, loaded.etag);
      toast.success(message);
      query.reload();
    } catch (cause) {
      toast.error(cause);
      if (cause instanceof ApiError && cause.status === 412) setStale(true);
    } finally {
      setBusy(false);
      setConfirmTerminate(false);
    }
  }

  function reload() {
    setStale(false);
    query.reload();
  }

  const manager = e?.managerId ? employees.data?.find((m) => m.id === e.managerId) : undefined;
  const rows: [string, React.ReactNode][] = e
    ? [
        ["Code", e.code],
        ["Email", e.email],
        ["Phone", e.phone || "—"],
        ["Hire date", e.hireDate],
        ["Date of birth", e.dateOfBirth || "—"],
        ["Termination date", e.terminationDate || "—"],
        ["Status", <StatusBadge key="s" status={e.status} />],
        ["Department", departments.data?.find((d) => d.id === e.departmentId)?.name ?? "—"],
        ["Designation", designations.data?.find((d) => d.id === e.designationId)?.title ?? "—"],
        ["Manager", e.managerId ? (manager ? fullName(manager) : "…") : "None"],
      ]
    : [];

  return (
    <>
      <Link href="/employees" className="mb-3 inline-block text-sm text-indigo-600 hover:underline">
        ← Back to employees
      </Link>
      <PageHeader title={e ? fullName(e) : "Employee"} />
      {query.loading && !loaded && <Spinner />}
      {query.error && <ErrorAlert error={query.error} onRetry={query.reload} />}
      {stale && (
        <div role="alert" className="mb-4 flex flex-wrap items-center justify-between gap-3 rounded-lg border border-amber-300 bg-amber-50 p-4 text-sm text-amber-900">
          <span>This employee was changed by someone else. Reload to get the latest version before editing again.</span>
          <Button variant="secondary" onClick={reload}>
            Reload
          </Button>
        </div>
      )}
      {loaded && e && (
        <div className="grid gap-6 xl:grid-cols-2">
          <Card title="Details">
            <dl className="grid grid-cols-1 gap-x-6 gap-y-3 sm:grid-cols-[10rem_1fr]">
              {rows.map(([label, value]) => (
                <div key={label} className="contents">
                  <dt className="text-sm font-medium text-slate-500">{label}</dt>
                  <dd className="text-sm text-slate-900">{value}</dd>
                </div>
              ))}
            </dl>
            {canEdit && (
              <div className="mt-6 flex flex-wrap gap-3">
                <Button variant="secondary" disabled={busy || e.status !== "Active"} onClick={() => runAction("deactivate", "Employee deactivated.")}>
                  Deactivate
                </Button>
                <Button variant="secondary" disabled={busy || e.status !== "OnLeave"} onClick={() => runAction("activate", "Employee re-activated.")}>
                  Re-activate
                </Button>
                <Button variant="danger" disabled={busy || e.status === "Terminated"} onClick={() => setConfirmTerminate(true)}>
                  Terminate
                </Button>
              </div>
            )}
          </Card>
          {canEdit && (
            <Card title="Edit employee">
              <EditForm key={loaded.etag ?? "none"} loaded={loaded} onSaved={reload} onStale={() => setStale(true)} />
            </Card>
          )}
        </div>
      )}
      <ConfirmDialog
        open={confirmTerminate}
        title="Terminate employee?"
        message={`This marks ${e ? fullName(e) : "the employee"} as terminated effective today. It cannot be undone from this screen.`}
        confirmLabel="Terminate"
        danger
        busy={busy}
        onConfirm={() => runAction("terminate", "Employee terminated.")}
        onCancel={() => setConfirmTerminate(false)}
      />
    </>
  );
}
