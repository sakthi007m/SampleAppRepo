"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { Suspense, useCallback, useState, type FormEvent } from "react";
import { useAuth } from "@/components/auth-provider";
import { DataTable, type Column } from "@/components/data-table";
import { useToast } from "@/components/toast";
import { Button, Card, Field, PageHeader, Spinner, StatusBadge, inputClass } from "@/components/ui";
import { api, type Employee } from "@/lib/api";
import { isHrOrAdmin } from "@/lib/auth";
import { fullName, useDebounced, usePaged, useQuery } from "@/lib/hooks";

type FormErrors = Partial<Record<"code" | "firstName" | "lastName" | "email" | "hireDate" | "departmentId" | "designationId", string>>;

const EMPTY_FORM = { code: "", firstName: "", lastName: "", email: "", hireDate: "", departmentId: "", designationId: "", phone: "", managerId: "" };

function CreateEmployeeCard({ onCreated }: { onCreated: () => void }) {
  const toast = useToast();
  const departments = useQuery(api.listDepartments);
  const designations = useQuery(api.listDesignations);
  const employees = useQuery(api.listEmployees);
  const [form, setForm] = useState(EMPTY_FORM);
  const [errors, setErrors] = useState<FormErrors>({});
  const [saving, setSaving] = useState(false);
  const set = (key: keyof typeof form) => (value: string) => setForm((f) => ({ ...f, [key]: value }));

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const next: FormErrors = {};
    if (form.code.trim() === "") next.code = "Code is required.";
    else if (form.code.trim().length > 50) next.code = "Code must be 50 characters or fewer.";
    if (form.firstName.trim() === "") next.firstName = "First name is required.";
    if (form.lastName.trim() === "") next.lastName = "Last name is required.";
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(form.email.trim())) next.email = "Enter a valid email address.";
    if (form.hireDate === "") next.hireDate = "Hire date is required.";
    if (form.departmentId === "") next.departmentId = "Select a department.";
    if (form.designationId === "") next.designationId = "Select a designation.";
    setErrors(next);
    if (Object.keys(next).length > 0) return;

    setSaving(true);
    try {
      const created = await api.createEmployee({
        code: form.code.trim(),
        firstName: form.firstName.trim(),
        lastName: form.lastName.trim(),
        email: form.email.trim(),
        hireDate: form.hireDate,
        departmentId: form.departmentId,
        designationId: form.designationId,
        phone: form.phone.trim() || null,
        managerId: form.managerId || null,
      });
      toast.success(`Employee ${fullName(created)} created.`);
      setForm(EMPTY_FORM);
      onCreated();
    } catch (cause) {
      toast.error(cause);
    } finally {
      setSaving(false);
    }
  }

  const text = (id: string, label: string, key: keyof typeof form, extra: { type?: string; error?: string } = {}) => (
    <Field label={label} htmlFor={id} error={extra.error}>
      <input id={id} type={extra.type ?? "text"} className={inputClass} value={form[key]} onChange={(e) => set(key)(e.target.value)} aria-invalid={!!extra.error} aria-describedby={extra.error ? `${id}-error` : undefined} />
    </Field>
  );

  return (
    <Card title="New employee">
      <form onSubmit={onSubmit} noValidate className="space-y-4">
        {text("emp-code", "Code", "code", { error: errors.code })}
        {text("emp-first", "First name", "firstName", { error: errors.firstName })}
        {text("emp-last", "Last name", "lastName", { error: errors.lastName })}
        {text("emp-email", "Email", "email", { type: "email", error: errors.email })}
        {text("emp-hire", "Hire date", "hireDate", { type: "date", error: errors.hireDate })}
        <Field label="Department" htmlFor="emp-dept" error={errors.departmentId}>
          <select id="emp-dept" className={inputClass} value={form.departmentId} onChange={(e) => set("departmentId")(e.target.value)}>
            <option value="">Select a department…</option>
            {departments.data?.map((d) => (
              <option key={d.id} value={d.id}>
                {d.name}
              </option>
            ))}
          </select>
        </Field>
        <Field label="Designation" htmlFor="emp-desig" error={errors.designationId}>
          <select id="emp-desig" className={inputClass} value={form.designationId} onChange={(e) => set("designationId")(e.target.value)}>
            <option value="">Select a designation…</option>
            {designations.data?.map((d) => (
              <option key={d.id} value={d.id}>
                {d.title}
              </option>
            ))}
          </select>
        </Field>
        {text("emp-phone", "Phone (optional)", "phone")}
        <Field label="Manager (optional)" htmlFor="emp-manager">
          <select id="emp-manager" className={inputClass} value={form.managerId} onChange={(e) => set("managerId")(e.target.value)}>
            <option value="">No manager</option>
            {employees.data?.map((m) => (
              <option key={m.id} value={m.id}>
                {fullName(m)} ({m.code})
              </option>
            ))}
          </select>
        </Field>
        <Button type="submit" disabled={saving}>
          {saving ? "Creating…" : "Create employee"}
        </Button>
      </form>
    </Card>
  );
}

function EmployeesView() {
  const { role } = useAuth();
  const initialSearch = useSearchParams().get("search") ?? "";
  const departments = useQuery(api.listDepartments);
  const designations = useQuery(api.listDesignations);

  const [search, setSearch] = useState(initialSearch);
  const [departmentId, setDepartmentId] = useState("");
  const [status, setStatus] = useState("");
  const debouncedSearch = useDebounced(search.trim());

  const load = useCallback(
    (page: number, pageSize: number) =>
      api.searchEmployees({ search: debouncedSearch, departmentId, status, page, pageSize }),
    [debouncedSearch, departmentId, status],
  );
  const list = usePaged(load, `${debouncedSearch}|${departmentId}|${status}`);

  const departmentName = (id: string) => departments.data?.find((d) => d.id === id)?.name ?? "—";
  const designationTitle = (id: string) => designations.data?.find((d) => d.id === id)?.title ?? "—";

  const columns: Column<Employee>[] = [
    { key: "code", header: "Code", render: (e) => e.code, sortValue: (e) => e.code ?? "" },
    {
      key: "name",
      header: "Name",
      sortValue: (e) => fullName(e).toLowerCase(),
      render: (e) => (
        <Link href={`/employees/${e.id}`} className="font-medium text-indigo-600 hover:underline">
          {fullName(e)}
        </Link>
      ),
    },
    { key: "email", header: "Email", render: (e) => e.email },
    { key: "department", header: "Department", render: (e) => departmentName(e.departmentId), sortValue: (e) => departmentName(e.departmentId) },
    { key: "designation", header: "Designation", render: (e) => designationTitle(e.designationId) },
    { key: "status", header: "Status", render: (e) => <StatusBadge status={e.status} />, sortValue: (e) => e.status },
  ];

  return (
    <>
      <PageHeader title="Employees" />
      <div className="grid gap-6 xl:grid-cols-3">
        <Card title="All employees" className={isHrOrAdmin(role) ? "xl:col-span-2" : "xl:col-span-3"}>
          <div className="mb-4 grid gap-3 sm:grid-cols-3">
            <Field label="Search" htmlFor="emp-search">
              <input id="emp-search" type="search" placeholder="Code, name or email" className={inputClass} value={search} onChange={(e) => setSearch(e.target.value)} />
            </Field>
            <Field label="Department" htmlFor="emp-filter-dept">
              <select id="emp-filter-dept" className={inputClass} value={departmentId} onChange={(e) => setDepartmentId(e.target.value)}>
                <option value="">All departments</option>
                {departments.data?.map((d) => (
                  <option key={d.id} value={d.id}>
                    {d.name}
                  </option>
                ))}
              </select>
            </Field>
            <Field label="Status" htmlFor="emp-filter-status">
              <select id="emp-filter-status" className={inputClass} value={status} onChange={(e) => setStatus(e.target.value)}>
                <option value="">Any status</option>
                <option value="Active">Active</option>
                <option value="OnLeave">On leave</option>
                <option value="Terminated">Terminated</option>
              </select>
            </Field>
          </div>
          <DataTable
            caption="Employees"
            columns={columns}
            rows={list.rows}
            rowKey={(e) => e.id}
            loading={list.loading}
            error={list.error}
            onRetry={list.reload}
            emptyMessage="No employees match these filters."
            paging={list.paging}
          />
        </Card>
        {isHrOrAdmin(role) && <CreateEmployeeCard onCreated={list.reload} />}
      </div>
    </>
  );
}

export default function EmployeesPage() {
  return (
    <Suspense fallback={<Spinner />}>
      <EmployeesView />
    </Suspense>
  );
}
