"use client";

import { useEffect, useRef, type ReactNode } from "react";
import { api, type Employee } from "@/lib/api";
import { fullName } from "@/lib/hooks";
import { useActingEmployeeId } from "@/lib/modules/use-module-query";
import { useQuery } from "@/lib/hooks";
import { Button, Card, ErrorAlert, inputClass } from "@/components/ui";

/** Picker for "who am I" – the API has no login in development. */
export function ActingEmployeePicker({ employees }: { employees: Employee[] }) {
  const [actingId, setActingId] = useActingEmployeeId();
  return (
    <div className="flex flex-wrap items-center gap-2 text-sm">
      <label htmlFor="acting-employee" className="font-medium text-slate-700">
        Acting as
      </label>
      <select
        id="acting-employee"
        className={`${inputClass} max-w-xs`}
        value={actingId}
        onChange={(e) => setActingId(e.target.value)}
      >
        <option value="">Select an employee…</option>
        {employees.map((e) => (
          <option key={e.id} value={e.id}>
            {fullName(e)} ({e.code})
          </option>
        ))}
      </select>
    </div>
  );
}

export interface EmployeeContext {
  employees: Employee[];
  actingId: string;
  acting: Employee | undefined;
  nameOf: (id: string | null | undefined) => string;
  loading: boolean;
  error: { title: string; detail: string | null } | null;
  reload: () => void;
}

export function useEmployeeContext(): EmployeeContext {
  const query = useQuery(api.listEmployees);
  const [actingId] = useActingEmployeeId();
  const employees = query.data ?? [];
  const byId = new Map(employees.map((e) => [e.id, e]));
  return {
    employees,
    actingId,
    acting: byId.get(actingId),
    nameOf: (id) => (id && byId.has(id) ? fullName(byId.get(id)) : id ? id.slice(0, 8) : "—"),
    loading: query.loading,
    error: query.error,
    reload: query.reload,
  };
}

/** Header strip with the acting-employee picker; shows a prompt until one is chosen. */
export function ActingBar({ ctx }: { ctx: EmployeeContext }) {
  return (
    <Card className="mb-6">
      <ActingEmployeePicker employees={ctx.employees} />
      {ctx.error && (
        <div className="mt-3">
          <ErrorAlert error={ctx.error} onRetry={ctx.reload} />
        </div>
      )}
    </Card>
  );
}

export function NeedActingEmployee({ what }: { what: string }) {
  return (
    <p className="rounded-lg border border-dashed border-slate-300 p-6 text-center text-sm text-slate-500">
      Select an employee in “Acting as” above to {what}.
    </p>
  );
}

export function Dialog({
  open,
  title,
  onClose,
  children,
}: {
  open: boolean;
  title: string;
  onClose: () => void;
  children: ReactNode;
}) {
  const ref = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const el = ref.current;
    if (!el) return;
    if (open && !el.open) el.showModal();
    if (!open && el.open) el.close();
  }, [open]);

  return (
    <dialog
      ref={ref}
      aria-labelledby="dialog-title"
      onClose={onClose}
      onClick={(e) => {
        if (e.target === ref.current) onClose();
      }}
      className="m-auto w-[calc(100vw-2rem)] max-w-lg rounded-xl border border-slate-200 bg-white p-0 text-slate-900 shadow-xl backdrop:bg-black/40"
    >
      {open && (
        <div className="p-5">
          <h2 id="dialog-title" className="mb-4 text-lg font-semibold">
            {title}
          </h2>
          {children}
        </div>
      )}
    </dialog>
  );
}

export function Pager({
  page,
  pageSize,
  total,
  onPage,
}: {
  page: number;
  pageSize: number;
  total: number;
  onPage: (page: number) => void;
}) {
  const pages = Math.max(1, Math.ceil(total / pageSize));
  return (
    <nav aria-label="Pagination" className="mt-4 flex items-center justify-between text-sm text-slate-600">
      <span>
        Page {page} of {pages} · {total} total
      </span>
      <span className="flex gap-2">
        <Button variant="secondary" disabled={page <= 1} onClick={() => onPage(page - 1)}>
          Previous
        </Button>
        <Button variant="secondary" disabled={page >= pages} onClick={() => onPage(page + 1)}>
          Next
        </Button>
      </span>
    </nav>
  );
}

export function Tabs<T extends string>({
  tabs,
  value,
  onChange,
  label,
}: {
  tabs: { id: T; label: string }[];
  value: T;
  onChange: (id: T) => void;
  label: string;
}) {
  return (
    <div role="tablist" aria-label={label} className="mb-5 flex flex-wrap gap-1 border-b border-slate-200">
      {tabs.map((t) => (
        <button
          key={t.id}
          type="button"
          role="tab"
          aria-selected={value === t.id}
          onClick={() => onChange(t.id)}
          className={`-mb-px border-b-2 px-3 py-2 text-sm font-medium focus-visible:outline-2 focus-visible:outline-indigo-600 ${
            value === t.id ? "border-indigo-600 text-indigo-700" : "border-transparent text-slate-600 hover:text-slate-900"
          }`}
        >
          {t.label}
        </button>
      ))}
    </div>
  );
}

export function FormErrors({ errors }: { errors: string[] }) {
  if (errors.length === 0) return null;
  return (
    <ul role="alert" className="mb-3 list-disc rounded-lg border border-red-200 bg-red-50 p-3 pl-7 text-sm text-red-900">
      {errors.map((e) => (
        <li key={e}>{e}</li>
      ))}
    </ul>
  );
}
