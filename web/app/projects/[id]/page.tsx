"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useCallback, useState, type FormEvent } from "react";
import { useAuth } from "@/components/auth-provider";
import { ConfirmDialog } from "@/components/confirm-dialog";
import { DataTable, type Column } from "@/components/data-table";
import { useToast } from "@/components/toast";
import { Button, Card, ErrorAlert, Field, PageHeader, Spinner, StatusBadge, inputClass } from "@/components/ui";
import { api, type Project, type ProjectAssignment, type ProjectStatus } from "@/lib/api";
import { isManagerOrAbove } from "@/lib/auth";
import { fullName, usePaged, useQuery } from "@/lib/hooks";

const STATUSES: ProjectStatus[] = ["Planned", "Active", "OnHold", "Completed", "Cancelled"];

function EditProject({ project, onSaved }: { project: Project; onSaved: () => void }) {
  const toast = useToast();
  const employees = useQuery(api.listEmployees);
  const [form, setForm] = useState({
    name: project.name ?? "",
    startDate: project.startDate,
    endDate: project.endDate ?? "",
    managerId: project.managerId,
    status: project.status as string,
    budget: String(project.budget),
  });
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [saving, setSaving] = useState(false);
  const set = (key: keyof typeof form) => (value: string) => setForm((f) => ({ ...f, [key]: value }));

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const next: Record<string, string> = {};
    if (form.name.trim() === "") next.name = "Name is required.";
    if (form.startDate === "") next.startDate = "Start date is required.";
    if (form.endDate !== "" && form.endDate < form.startDate) next.endDate = "End date cannot be before the start date.";
    if (!/^\d+(\.\d{1,2})?$/.test(form.budget)) next.budget = "Budget must be a non-negative number with at most 2 decimals.";
    setErrors(next);
    if (Object.keys(next).length > 0) return;

    setSaving(true);
    try {
      await api.updateProject(project.id, {
        name: form.name.trim(),
        startDate: form.startDate,
        endDate: form.endDate || null,
        managerId: form.managerId,
        status: form.status as ProjectStatus,
        budget: Number(form.budget),
      });
      toast.success("Project updated.");
      onSaved();
    } catch (cause) {
      toast.error(cause);
    } finally {
      setSaving(false);
    }
  }

  return (
    <form onSubmit={onSubmit} noValidate className="grid gap-4 sm:grid-cols-2">
      <Field label="Name" htmlFor="pe-name" error={errors.name}>
        <input id="pe-name" className={inputClass} value={form.name} onChange={(e) => set("name")(e.target.value)} />
      </Field>
      <Field label="Status" htmlFor="pe-status">
        <select id="pe-status" className={inputClass} value={form.status} onChange={(e) => set("status")(e.target.value)}>
          {STATUSES.map((s) => (
            <option key={s} value={s}>
              {s}
            </option>
          ))}
        </select>
      </Field>
      <Field label="Start date" htmlFor="pe-start" error={errors.startDate}>
        <input id="pe-start" type="date" className={inputClass} value={form.startDate} onChange={(e) => set("startDate")(e.target.value)} />
      </Field>
      <Field label="End date" htmlFor="pe-end" error={errors.endDate}>
        <input id="pe-end" type="date" className={inputClass} value={form.endDate} onChange={(e) => set("endDate")(e.target.value)} />
      </Field>
      <Field label="Manager" htmlFor="pe-manager">
        <select id="pe-manager" className={inputClass} value={form.managerId} onChange={(e) => set("managerId")(e.target.value)}>
          {employees.data?.map((m) => (
            <option key={m.id} value={m.id}>
              {fullName(m)} ({m.code})
            </option>
          ))}
        </select>
      </Field>
      <Field label="Budget" htmlFor="pe-budget" error={errors.budget}>
        <input id="pe-budget" inputMode="decimal" className={inputClass} value={form.budget} onChange={(e) => set("budget")(e.target.value)} />
      </Field>
      <div className="sm:col-span-2">
        <Button type="submit" disabled={saving}>
          {saving ? "Saving…" : "Save changes"}
        </Button>
      </div>
    </form>
  );
}

export default function ProjectDetailPage() {
  const { id } = useParams<{ id: string }>();
  const toast = useToast();
  const { role } = useAuth();
  const canEdit = isManagerOrAbove(role);
  const fetchProject = useCallback(() => api.getProject(id), [id]);
  const project = useQuery(fetchProject);
  const employees = useQuery(api.listEmployees);
  const load = useCallback((page: number, pageSize: number) => api.listAssignments(id, page, pageSize), [id]);
  const assignments = usePaged(load, id);
  const [toRemove, setToRemove] = useState<ProjectAssignment | null>(null);
  const [removing, setRemoving] = useState(false);

  const employeeName = (employeeId: string) => fullName(employees.data?.find((e) => e.id === employeeId));

  async function confirmRemove() {
    if (!toRemove) return;
    setRemoving(true);
    try {
      await api.removeAssignment(id, toRemove.id);
      toast.success("Assignment removed.");
      assignments.reload();
    } catch (cause) {
      toast.error(cause);
    } finally {
      setRemoving(false);
      setToRemove(null);
    }
  }

  const columns: Column<ProjectAssignment>[] = [
    { key: "employee", header: "Employee", render: (a) => employeeName(a.employeeId), sortValue: (a) => employeeName(a.employeeId) },
    { key: "role", header: "Role", render: (a) => a.role || "—" },
    { key: "alloc", header: "Allocation", render: (a) => `${a.allocationPercent}%`, sortValue: (a) => a.allocationPercent },
    { key: "start", header: "Start", render: (a) => a.startDate, sortValue: (a) => a.startDate },
    { key: "end", header: "End", render: (a) => a.endDate || "—" },
  ];
  if (canEdit) {
    columns.push({
      key: "actions",
      header: "Actions",
      render: (a) => (
        <Button variant="danger" onClick={() => setToRemove(a)} aria-label={`Remove ${employeeName(a.employeeId)} from project`}>
          Remove
        </Button>
      ),
    });
  }

  const p = project.data;
  return (
    <>
      <Link href="/projects" className="mb-3 inline-block text-sm text-indigo-600 hover:underline">
        ← Back to projects
      </Link>
      <PageHeader title={p ? `${p.code} — ${p.name}` : "Project"} />
      {project.loading && !p && <Spinner />}
      {project.error && <ErrorAlert error={project.error} onRetry={project.reload} />}
      {p && (
        <div className="space-y-6">
          <Card title="Details">
            <div className="mb-4">
              <StatusBadge status={p.status} />
            </div>
            {canEdit ? <EditProject key={`${p.id}-${p.status}-${p.budget}-${p.name}`} project={p} onSaved={project.reload} /> : <p className="text-sm text-slate-600">Only managers, HR and admins can edit projects.</p>}
          </Card>
          <Card title="Assignments">
            <DataTable
              caption="Project assignments"
              columns={columns}
              rows={assignments.rows}
              rowKey={(a) => a.id}
              loading={assignments.loading}
              error={assignments.error}
              onRetry={assignments.reload}
              emptyMessage="No employees are assigned to this project."
              paging={assignments.paging}
            />
          </Card>
        </div>
      )}
      <ConfirmDialog
        open={toRemove !== null}
        title="Remove assignment?"
        message={`${toRemove ? employeeName(toRemove.employeeId) : "This employee"} will be removed from the project.`}
        confirmLabel="Remove"
        danger
        busy={removing}
        onConfirm={confirmRemove}
        onCancel={() => setToRemove(null)}
      />
    </>
  );
}
