"use client";

import { useCallback, useState, type FormEvent } from "react";
import { useAuth } from "@/components/auth-provider";
import { ConfirmDialog } from "@/components/confirm-dialog";
import { DataTable, type Column } from "@/components/data-table";
import { useToast } from "@/components/toast";
import { Button, Card, Field, PageHeader, inputClass } from "@/components/ui";
import { api, type Holiday } from "@/lib/api";
import { isHrOrAdmin } from "@/lib/auth";
import { useQuery } from "@/lib/hooks";

export default function HolidaysPage() {
  const { role } = useAuth();
  const toast = useToast();
  const canEdit = isHrOrAdmin(role);
  const [year, setYear] = useState(new Date().getFullYear());
  const fetcher = useCallback(() => api.listHolidays(year), [year]);
  const list = useQuery(fetcher);
  const [editing, setEditing] = useState<Holiday | null>(null);
  const [form, setForm] = useState({ date: "", name: "", location: "" });
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [saving, setSaving] = useState(false);
  const [toDelete, setToDelete] = useState<Holiday | null>(null);

  function startEdit(h: Holiday | null) {
    setEditing(h);
    setForm({ date: h?.date ?? "", name: h?.name ?? "", location: h?.location ?? "" });
    setErrors({});
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const next: Record<string, string> = {};
    if (form.date === "") next.date = "Date is required.";
    if (form.name.trim() === "") next.name = "Name is required.";
    else if (form.name.trim().length > 200) next.name = "Name must be 200 characters or fewer.";
    if (form.location.trim().length > 100) next.location = "Location must be 100 characters or fewer.";
    setErrors(next);
    if (Object.keys(next).length > 0) return;
    setSaving(true);
    try {
      const input = { date: form.date, name: form.name.trim(), location: form.location.trim() || null };
      if (editing) await api.updateHoliday(editing.id, input);
      else await api.createHoliday(input);
      toast.success(`Holiday "${input.name}" ${editing ? "updated" : "created"}.`);
      startEdit(null);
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
      await api.deleteHoliday(toDelete.id);
      toast.success("Holiday deleted.");
      list.reload();
    } catch (cause) {
      toast.error(cause);
    } finally {
      setSaving(false);
      setToDelete(null);
    }
  }

  const columns: Column<Holiday>[] = [
    { key: "date", header: "Date", render: (h) => h.date, sortValue: (h) => h.date },
    { key: "name", header: "Name", render: (h) => h.name, sortValue: (h) => h.name },
    { key: "location", header: "Location", render: (h) => h.location || "All" },
  ];
  if (canEdit) {
    columns.push({
      key: "actions",
      header: "Actions",
      render: (h) => (
        <div className="flex gap-2">
          <Button variant="secondary" onClick={() => startEdit(h)} aria-label={`Edit ${h.name}`}>
            Edit
          </Button>
          <Button variant="danger" onClick={() => setToDelete(h)} aria-label={`Delete ${h.name}`}>
            Delete
          </Button>
        </div>
      ),
    });
  }

  return (
    <>
      <PageHeader title="Holidays" subtitle="Holidays are excluded from leave day counts." />
      <div className="grid gap-6 lg:grid-cols-3">
        <Card title="Holiday calendar" className={canEdit ? "lg:col-span-2" : "lg:col-span-3"}>
          <div className="mb-4 max-w-40">
            <Field label="Year" htmlFor="hol-year">
              <input id="hol-year" type="number" className={inputClass} value={year} onChange={(e) => setYear(Number(e.target.value) || new Date().getFullYear())} />
            </Field>
          </div>
          <DataTable caption="Holidays" columns={columns} rows={list.data} rowKey={(h) => h.id} loading={list.loading} error={list.error} onRetry={list.reload} emptyMessage="No holidays for this year." />
        </Card>
        {canEdit && (
          <Card title={editing ? "Edit holiday" : "New holiday"}>
            <form onSubmit={onSubmit} noValidate className="space-y-4">
              <Field label="Date" htmlFor="hol-date" error={errors.date}>
                <input id="hol-date" type="date" className={inputClass} value={form.date} onChange={(e) => setForm({ ...form, date: e.target.value })} />
              </Field>
              <Field label="Name" htmlFor="hol-name" error={errors.name}>
                <input id="hol-name" className={inputClass} value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} />
              </Field>
              <Field label="Location (optional)" htmlFor="hol-loc" error={errors.location}>
                <input id="hol-loc" className={inputClass} value={form.location} onChange={(e) => setForm({ ...form, location: e.target.value })} />
              </Field>
              <div className="flex gap-2">
                <Button type="submit" disabled={saving}>
                  {saving ? "Saving…" : editing ? "Save changes" : "Create holiday"}
                </Button>
                {editing && (
                  <Button type="button" variant="secondary" onClick={() => startEdit(null)}>
                    Cancel
                  </Button>
                )}
              </div>
            </form>
          </Card>
        )}
      </div>
      <ConfirmDialog open={toDelete !== null} title="Delete holiday?" message={`"${toDelete?.name ?? ""}" on ${toDelete?.date ?? ""} will be removed.`} confirmLabel="Delete" danger busy={saving} onConfirm={confirmDelete} onCancel={() => setToDelete(null)} />
    </>
  );
}
