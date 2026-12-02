"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";
import { api } from "@/lib/api";
import { fullName, useQuery } from "@/lib/hooks";
import { useToast } from "@/components/toast";
import { Button, Card, EmptyState, ErrorAlert, Field, PageHeader, Spinner, StatusBadge, Table, cellClass, inputClass } from "@/components/ui";

function CreateProjectForm({ onCreated }: { onCreated: () => void }) {
  const toast = useToast();
  const employees = useQuery(api.listEmployees);
  const [form, setForm] = useState({ code: "", name: "", startDate: "", managerId: "", description: "", budget: "" });
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [saving, setSaving] = useState(false);
  const set = (key: keyof typeof form) => (value: string) => setForm((f) => ({ ...f, [key]: value }));

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const next: Record<string, string> = {};
    if (form.code.trim() === "") next.code = "Code is required.";
    else if (form.code.trim().length > 50) next.code = "Code must be 50 characters or fewer.";
    if (form.name.trim() === "") next.name = "Name is required.";
    if (form.startDate === "") next.startDate = "Start date is required.";
    if (form.managerId === "") next.managerId = "Select a manager.";
    if (form.budget !== "" && (!/^\d+(\.\d{1,2})?$/.test(form.budget))) next.budget = "Budget must be a non-negative number with at most 2 decimals.";
    setErrors(next);
    if (Object.keys(next).length > 0) return;

    setSaving(true);
    try {
      await api.createProject({
        code: form.code.trim(),
        name: form.name.trim(),
        startDate: form.startDate,
        managerId: form.managerId,
        description: form.description.trim() || null,
        budget: form.budget === "" ? undefined : Number(form.budget),
      });
      toast.success(`Project "${form.name.trim()}" created.`);
      setForm({ code: "", name: "", startDate: "", managerId: "", description: "", budget: "" });
      onCreated();
    } catch (cause) {
      toast.error(cause);
    } finally {
      setSaving(false);
    }
  }

  const input = (id: string, label: string, key: keyof typeof form, type = "text") => (
    <Field label={label} htmlFor={id} error={errors[key]}>
      <input id={id} type={type} className={inputClass} value={form[key]} onChange={(e) => set(key)(e.target.value)} aria-invalid={!!errors[key]} aria-describedby={errors[key] ? `${id}-error` : undefined} />
    </Field>
  );

  return (
    <Card title="New project">
      <form onSubmit={onSubmit} noValidate className="space-y-4">
        {input("proj-code", "Code", "code")}
        {input("proj-name", "Name", "name")}
        {input("proj-start", "Start date", "startDate", "date")}
        <Field label="Manager" htmlFor="proj-manager" error={errors.managerId}>
          <select id="proj-manager" className={inputClass} value={form.managerId} onChange={(e) => set("managerId")(e.target.value)}>
            <option value="">Select a manager…</option>
            {employees.data?.map((m) => (
              <option key={m.id} value={m.id}>
                {fullName(m)} ({m.code})
              </option>
            ))}
          </select>
        </Field>
        {input("proj-budget", "Budget (optional)", "budget")}
        <Field label="Description (optional)" htmlFor="proj-desc">
          <textarea id="proj-desc" rows={2} className={inputClass} value={form.description} onChange={(e) => set("description")(e.target.value)} />
        </Field>
        <Button type="submit" disabled={saving}>
          {saving ? "Creating…" : "Create project"}
        </Button>
      </form>
    </Card>
  );
}

function AssignForm({ projects }: { projects: { id: string; code: string | null; name: string | null }[] }) {
  const toast = useToast();
  const employees = useQuery(api.listEmployees);
  const [form, setForm] = useState({ projectId: "", employeeId: "", startDate: "", endDate: "", allocation: "100", role: "" });
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [saving, setSaving] = useState(false);
  const set = (key: keyof typeof form) => (value: string) => setForm((f) => ({ ...f, [key]: value }));

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const next: Record<string, string> = {};
    if (form.projectId === "") next.projectId = "Select a project.";
    if (form.employeeId === "") next.employeeId = "Select an employee.";
    if (form.startDate === "") next.startDate = "Start date is required.";
    if (form.endDate !== "" && form.startDate !== "" && form.endDate < form.startDate) next.endDate = "End date cannot be before the start date.";
    const allocation = Number(form.allocation);
    if (!/^\d+(\.\d+)?$/.test(form.allocation) || allocation <= 0 || allocation > 100) next.allocation = "Allocation must be greater than 0 and at most 100.";
    setErrors(next);
    if (Object.keys(next).length > 0) return;

    setSaving(true);
    try {
      await api.assignEmployee(form.projectId, {
        employeeId: form.employeeId,
        startDate: form.startDate,
        endDate: form.endDate || null,
        allocationPercent: allocation,
        role: form.role.trim() || null,
      });
      toast.success("Employee assigned to project.");
      setForm((f) => ({ ...f, employeeId: "", role: "" }));
    } catch (cause) {
      toast.error(cause);
    } finally {
      setSaving(false);
    }
  }

  return (
    <Card title="Assign employee to project">
      <form onSubmit={onSubmit} noValidate className="grid gap-4 sm:grid-cols-2">
        <Field label="Project" htmlFor="as-project" error={errors.projectId}>
          <select id="as-project" className={inputClass} value={form.projectId} onChange={(e) => set("projectId")(e.target.value)}>
            <option value="">Select a project…</option>
            {projects.map((p) => (
              <option key={p.id} value={p.id}>
                {p.code} — {p.name}
              </option>
            ))}
          </select>
        </Field>
        <Field label="Employee" htmlFor="as-employee" error={errors.employeeId}>
          <select id="as-employee" className={inputClass} value={form.employeeId} onChange={(e) => set("employeeId")(e.target.value)}>
            <option value="">Select an employee…</option>
            {employees.data?.map((m) => (
              <option key={m.id} value={m.id}>
                {fullName(m)} ({m.code})
              </option>
            ))}
          </select>
        </Field>
        <Field label="Start date" htmlFor="as-start" error={errors.startDate}>
          <input id="as-start" type="date" className={inputClass} value={form.startDate} onChange={(e) => set("startDate")(e.target.value)} />
        </Field>
        <Field label="End date (optional)" htmlFor="as-end" error={errors.endDate}>
          <input id="as-end" type="date" className={inputClass} value={form.endDate} onChange={(e) => set("endDate")(e.target.value)} />
        </Field>
        <Field label="Allocation %" htmlFor="as-alloc" error={errors.allocation}>
          <input id="as-alloc" inputMode="decimal" className={inputClass} value={form.allocation} onChange={(e) => set("allocation")(e.target.value)} />
        </Field>
        <Field label="Role (optional)" htmlFor="as-role">
          <input id="as-role" className={inputClass} value={form.role} onChange={(e) => set("role")(e.target.value)} />
        </Field>
        <div className="sm:col-span-2">
          <Button type="submit" disabled={saving}>
            {saving ? "Assigning…" : "Assign employee"}
          </Button>
        </div>
      </form>
    </Card>
  );
}

export default function ProjectsPage() {
  const projects = useQuery(api.listProjects);
  const employees = useQuery(api.listEmployees);
  const managerName = (id: string) => fullName(employees.data?.find((e) => e.id === id));

  return (
    <>
      <PageHeader title="Projects" />
      <div className="grid gap-6 xl:grid-cols-3">
        <div className="space-y-6 xl:col-span-2">
          <Card title="All projects">
            {projects.loading && <Spinner />}
            {projects.error && <ErrorAlert error={projects.error} onRetry={projects.reload} />}
            {projects.data && projects.data.length === 0 && <EmptyState message="No projects yet. Create the first one." />}
            {projects.data && projects.data.length > 0 && (
              <Table headers={["Code", "Name", "Manager", "Start", "Status", "Budget"]}>
                {projects.data.map((p) => (
                  <tr key={p.id}>
                    <td className={cellClass}>{p.code}</td>
                    <td className={`${cellClass} font-medium`}>
                      <Link href={`/projects/${p.id}`} className="text-indigo-600 hover:underline">
                        {p.name}
                      </Link>
                    </td>
                    <td className={cellClass}>{managerName(p.managerId)}</td>
                    <td className={cellClass}>{p.startDate}</td>
                    <td className={cellClass}>
                      <StatusBadge status={p.status} />
                    </td>
                    <td className={cellClass}>{p.budget.toLocaleString(undefined, { minimumFractionDigits: 2 })}</td>
                  </tr>
                ))}
              </Table>
            )}
          </Card>
          <AssignForm projects={projects.data ?? []} />
        </div>
        <CreateProjectForm onCreated={projects.reload} />
      </div>
    </>
  );
}
