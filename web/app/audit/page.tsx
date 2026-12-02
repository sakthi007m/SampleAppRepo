"use client";

import { useCallback, useState } from "react";
import { useAuth } from "@/components/auth-provider";
import { DataTable, type Column } from "@/components/data-table";
import { Card, EmptyState, Field, PageHeader, inputClass } from "@/components/ui";
import { api, type AuditLog } from "@/lib/api";
import { isHrOrAdmin } from "@/lib/auth";
import { useDebounced, usePaged } from "@/lib/hooks";

export default function AuditPage() {
  const { role } = useAuth();
  const [filters, setFilters] = useState({ entityName: "", entityId: "", actorId: "", action: "", from: "", to: "" });
  const [expanded, setExpanded] = useState<string | null>(null);
  const debounced = useDebounced(filters);
  const load = useCallback(
    (page: number, pageSize: number) => {
      const query: Record<string, string | number | undefined> = { page, pageSize };
      for (const [key, value] of Object.entries(debounced)) {
        const trimmed = value.trim();
        if (trimmed !== "") query[key] = key === "to" ? `${trimmed}T23:59:59Z` : key === "from" ? `${trimmed}T00:00:00Z` : trimmed;
      }
      return api.listAuditLogs(query);
    },
    [debounced],
  );
  const list = usePaged(load, JSON.stringify(debounced), 25);

  if (!isHrOrAdmin(role)) {
    return (
      <>
        <PageHeader title="Audit log" />
        <EmptyState message="The audit log is available to HR and Admin users only." />
      </>
    );
  }

  const set = (key: keyof typeof filters) => (value: string) => setFilters((f) => ({ ...f, [key]: value }));
  const columns: Column<AuditLog>[] = [
    { key: "time", header: "When", render: (l) => new Date(l.createdAt).toLocaleString(), sortValue: (l) => l.createdAt },
    { key: "entity", header: "Entity", render: (l) => l.entityName, sortValue: (l) => l.entityName },
    { key: "entityId", header: "Entity ID", render: (l) => <code className="text-xs">{l.entityId}</code> },
    { key: "action", header: "Action", render: (l) => l.action, sortValue: (l) => l.action },
    { key: "actor", header: "Actor", render: (l) => (l.actorId ? <code className="text-xs">{l.actorId}</code> : "system") },
    {
      key: "changes",
      header: "Changes",
      render: (l) =>
        l.oldValues || l.newValues ? (
          <button type="button" className="text-indigo-600 hover:underline" aria-expanded={expanded === l.id} onClick={() => setExpanded(expanded === l.id ? null : l.id)}>
            {expanded === l.id ? "Hide" : "Show"}
          </button>
        ) : (
          "—"
        ),
    },
  ];
  const open = list.rows?.find((l) => l.id === expanded);

  return (
    <>
      <PageHeader title="Audit log" />
      <Card>
        <div className="mb-4 grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
          <Field label="Entity name" htmlFor="au-entity">
            <input id="au-entity" className={inputClass} value={filters.entityName} onChange={(e) => set("entityName")(e.target.value)} />
          </Field>
          <Field label="Entity ID" htmlFor="au-eid">
            <input id="au-eid" className={inputClass} value={filters.entityId} onChange={(e) => set("entityId")(e.target.value)} />
          </Field>
          <Field label="Actor ID" htmlFor="au-actor">
            <input id="au-actor" className={inputClass} value={filters.actorId} onChange={(e) => set("actorId")(e.target.value)} />
          </Field>
          <Field label="Action" htmlFor="au-action">
            <input id="au-action" className={inputClass} value={filters.action} onChange={(e) => set("action")(e.target.value)} />
          </Field>
          <Field label="From" htmlFor="au-from">
            <input id="au-from" type="date" className={inputClass} value={filters.from} onChange={(e) => set("from")(e.target.value)} />
          </Field>
          <Field label="To" htmlFor="au-to">
            <input id="au-to" type="date" className={inputClass} value={filters.to} onChange={(e) => set("to")(e.target.value)} />
          </Field>
        </div>
        <DataTable caption="Audit log" columns={columns} rows={list.rows} rowKey={(l) => l.id} loading={list.loading} error={list.error} onRetry={list.reload} emptyMessage="No audit entries match these filters." paging={list.paging} />
        {open && (
          <div className="mt-4 grid gap-4 md:grid-cols-2">
            <div>
              <h3 className="mb-1 text-sm font-semibold text-slate-700">Old values</h3>
              <pre className="overflow-x-auto rounded-lg bg-slate-50 p-3 text-xs">{open.oldValues ?? "—"}</pre>
            </div>
            <div>
              <h3 className="mb-1 text-sm font-semibold text-slate-700">New values</h3>
              <pre className="overflow-x-auto rounded-lg bg-slate-50 p-3 text-xs">{open.newValues ?? "—"}</pre>
            </div>
          </div>
        )}
      </Card>
    </>
  );
}
