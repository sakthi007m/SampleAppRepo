"use client";

import { useState, type FormEvent } from "react";
import { ConfirmDialog } from "@/components/confirm-dialog";
import { DataTable, type Column } from "@/components/data-table";
import { useToast } from "@/components/toast";
import { Button, Card, Field, PageHeader, inputClass } from "@/components/ui";
import { api, type ReportDefinition, type ReportFilterValue, type ReportSourceModule } from "@/lib/api";
import { useQuery } from "@/lib/hooks";

const SOURCE_MODULES: ReportSourceModule[] = ["Employees", "Attendance", "Leave", "Expenses", "Payroll", "Performance"];

export default function ReportsPage() {
  const toast = useToast();
  const catalog = useQuery(api.getReportFieldCatalog);
  const list = useQuery(api.listReports);

  const [name, setName] = useState("");
  const [sourceModule, setSourceModule] = useState<ReportSourceModule>("Employees");
  const [selectedFields, setSelectedFields] = useState<string[]>([]);
  const [filters, setFilters] = useState<ReportFilterValue[]>([]);
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [saving, setSaving] = useState(false);
  const [toDelete, setToDelete] = useState<ReportDefinition | null>(null);

  const availableFields = catalog.data?.[sourceModule] ?? [];

  function toggleField(field: string) {
    setSelectedFields((prev) => (prev.includes(field) ? prev.filter((f) => f !== field) : [...prev, field]));
  }

  function changeSourceModule(next: ReportSourceModule) {
    setSourceModule(next);
    setSelectedFields([]);
    setFilters([]);
  }

  function addFilter() {
    if (availableFields.length === 0) return;
    setFilters((prev) => [...prev, { field: availableFields[0], value: "" }]);
  }

  function updateFilter(index: number, patch: Partial<ReportFilterValue>) {
    setFilters((prev) => prev.map((f, i) => (i === index ? { ...f, ...patch } : f)));
  }

  function removeFilter(index: number) {
    setFilters((prev) => prev.filter((_, i) => i !== index));
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const next: Record<string, string> = {};
    if (name.trim() === "") next.name = "Report name is required.";
    if (selectedFields.length === 0) next.fields = "Pick at least one field.";
    setErrors(next);
    if (Object.keys(next).length > 0) return;

    setSaving(true);
    try {
      await api.createReport({
        name: name.trim(),
        sourceModule,
        fields: selectedFields,
        filters: filters.filter((f) => f.value.trim() !== ""),
      });
      toast.success(`Report "${name.trim()}" saved.`);
      setName("");
      setSelectedFields([]);
      setFilters([]);
      list.reload();
    } catch (cause) {
      toast.error(cause);
    } finally {
      setSaving(false);
    }
  }

  async function confirmDelete() {
    if (!toDelete) return;
    setSaving(true);
    try {
      await api.deleteReport(toDelete.id);
      toast.success("Report deleted.");
      list.reload();
    } catch (cause) {
      toast.error(cause);
    } finally {
      setSaving(false);
      setToDelete(null);
    }
  }

  const columns: Column<ReportDefinition>[] = [
    { key: "name", header: "Name", render: (r) => r.name },
    { key: "sourceModule", header: "Source", render: (r) => r.sourceModule },
    { key: "fields", header: "Fields", render: (r) => r.fields.join(", ") },
    {
      key: "actions",
      header: "Actions",
      render: (r) => (
        <div className="flex gap-2">
          <a href={api.reportExportUrl(r.id, "csv")} download className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50">
            CSV
          </a>
          <a href={api.reportExportUrl(r.id, "xlsx")} download className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50">
            Excel
          </a>
          <Button variant="danger" onClick={() => setToDelete(r)} aria-label={`Delete ${r.name}`}>
            Delete
          </Button>
        </div>
      ),
    },
  ];

  return (
    <>
      <PageHeader title="Reports" subtitle="Pick fields and filters from a source module, save, and export as CSV or Excel." />
      <div className="grid gap-6 lg:grid-cols-3">
        <Card title="Saved reports" className="lg:col-span-2">
          <DataTable caption="Reports" columns={columns} rows={list.data} rowKey={(r) => r.id} loading={list.loading} error={list.error} onRetry={list.reload} emptyMessage="No reports saved yet." />
        </Card>
        <Card title="New report">
          <form onSubmit={onSubmit} noValidate className="space-y-4">
            <Field label="Name" htmlFor="rep-name" error={errors.name}>
              <input id="rep-name" className={inputClass} value={name} onChange={(e) => setName(e.target.value)} />
            </Field>
            <Field label="Source" htmlFor="rep-source">
              <select
                id="rep-source"
                className={inputClass}
                value={sourceModule}
                onChange={(e) => changeSourceModule(e.target.value as ReportSourceModule)}
              >
                {SOURCE_MODULES.map((m) => (
                  <option key={m} value={m}>
                    {m}
                  </option>
                ))}
              </select>
            </Field>
            <Field label="Fields" htmlFor="rep-fields" error={errors.fields}>
              <div id="rep-fields" className="flex flex-wrap gap-3">
                {availableFields.map((field) => (
                  <label key={field} className="flex items-center gap-1.5 text-sm text-slate-700">
                    <input type="checkbox" checked={selectedFields.includes(field)} onChange={() => toggleField(field)} />
                    {field}
                  </label>
                ))}
              </div>
            </Field>
            <div>
              <div className="mb-1.5 flex items-center justify-between">
                <span className="text-sm font-medium text-slate-700">Filters (optional, equality only)</span>
                <Button type="button" variant="secondary" onClick={addFilter} disabled={availableFields.length === 0}>
                  + Add filter
                </Button>
              </div>
              <div className="space-y-2">
                {filters.map((f, i) => (
                  <div key={i} className="flex gap-2">
                    <select className={inputClass} value={f.field} onChange={(e) => updateFilter(i, { field: e.target.value })}>
                      {availableFields.map((field) => (
                        <option key={field} value={field}>
                          {field}
                        </option>
                      ))}
                    </select>
                    <input
                      className={inputClass}
                      placeholder="equals…"
                      value={f.value}
                      onChange={(e) => updateFilter(i, { value: e.target.value })}
                    />
                    <Button type="button" variant="secondary" onClick={() => removeFilter(i)} aria-label="Remove filter">
                      ×
                    </Button>
                  </div>
                ))}
              </div>
            </div>
            <Button type="submit" disabled={saving}>
              {saving ? "Saving…" : "Save report"}
            </Button>
          </form>
        </Card>
      </div>
      <ConfirmDialog open={toDelete !== null} title="Delete report?" message={`"${toDelete?.name ?? ""}" will be removed.`} confirmLabel="Delete" danger busy={saving} onConfirm={confirmDelete} onCancel={() => setToDelete(null)} />
    </>
  );
}
