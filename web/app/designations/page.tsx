"use client";

import { useState, type FormEvent } from "react";
import { api, type Designation } from "@/lib/api";
import { useQuery } from "@/lib/hooks";
import { useAuth } from "@/components/auth-provider";
import { ConfirmDialog } from "@/components/confirm-dialog";
import { useToast } from "@/components/toast";
import { Button, Card, EmptyState, ErrorAlert, Field, PageHeader, Spinner, Table, cellClass, inputClass } from "@/components/ui";
import { isHrOrAdmin } from "@/lib/auth";

export default function DesignationsPage() {
  const toast = useToast();
  const { role } = useAuth();
  const canEdit = isHrOrAdmin(role);
  const { data, error, loading, reload } = useQuery(api.listDesignations);
  const [editing, setEditing] = useState<Designation | null>(null);
  const [title, setTitle] = useState("");
  const [level, setLevel] = useState("1");
  const [errors, setErrors] = useState<{ title?: string; level?: string }>({});
  const [saving, setSaving] = useState(false);
  const [toDelete, setToDelete] = useState<Designation | null>(null);

  function startEdit(d: Designation | null) {
    setEditing(d);
    setTitle(d?.title ?? "");
    setLevel(String(d?.level ?? 1));
    setErrors({});
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const next: { title?: string; level?: string } = {};
    const trimmed = title.trim();
    const levelNumber = Number(level);
    if (trimmed === "") next.title = "Title is required.";
    else if (trimmed.length > 200) next.title = "Title must be 200 characters or fewer.";
    if (!Number.isInteger(levelNumber) || levelNumber < 1) next.level = "Level must be a whole number of 1 or more.";
    setErrors(next);
    if (Object.keys(next).length > 0) return;

    setSaving(true);
    try {
      const input = { title: trimmed, level: levelNumber };
      if (editing) await api.updateDesignation(editing.id, input);
      else await api.createDesignation(input);
      toast.success(`Designation "${trimmed}" ${editing ? "updated" : "created"}.`);
      startEdit(null);
      reload();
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
      await api.deleteDesignation(toDelete.id);
      toast.success(`Designation "${toDelete.title}" deleted.`);
      reload();
    } catch (cause) {
      toast.error(cause);
    } finally {
      setSaving(false);
      setToDelete(null);
    }
  }

  return (
    <>
      <PageHeader title="Designations" />
      <div className="grid gap-6 lg:grid-cols-3">
        <Card title="All designations" className={canEdit ? "lg:col-span-2" : "lg:col-span-3"}>
          {loading && <Spinner />}
          {error && <ErrorAlert error={error} onRetry={reload} />}
          {data && data.length === 0 && <EmptyState message="No designations yet. Create the first one." />}
          {data && data.length > 0 && (
            <Table headers={canEdit ? ["Title", "Level", "Actions"] : ["Title", "Level"]}>
              {data.map((d) => (
                <tr key={d.id}>
                  <td className={`${cellClass} font-medium`}>{d.title}</td>
                  <td className={cellClass}>{d.level}</td>
                  {canEdit && (
                    <td className={`${cellClass} space-x-2 whitespace-nowrap`}>
                      <Button variant="secondary" onClick={() => startEdit(d)} aria-label={`Edit ${d.title}`}>
                        Edit
                      </Button>
                      <Button variant="danger" onClick={() => setToDelete(d)} aria-label={`Delete ${d.title}`}>
                        Delete
                      </Button>
                    </td>
                  )}
                </tr>
              ))}
            </Table>
          )}
        </Card>
        {canEdit && (
          <Card title={editing ? "Edit designation" : "New designation"}>
            <form onSubmit={onSubmit} noValidate className="space-y-4">
              <Field label="Title" htmlFor="desig-title" error={errors.title}>
                <input id="desig-title" className={inputClass} value={title} maxLength={200} onChange={(e) => setTitle(e.target.value)} aria-invalid={!!errors.title} aria-describedby={errors.title ? "desig-title-error" : undefined} />
              </Field>
              <Field label="Level" htmlFor="desig-level" error={errors.level}>
                <input id="desig-level" type="number" min={1} step={1} className={inputClass} value={level} onChange={(e) => setLevel(e.target.value)} aria-invalid={!!errors.level} aria-describedby={errors.level ? "desig-level-error" : undefined} />
              </Field>
              <div className="flex gap-2">
                <Button type="submit" disabled={saving}>
                  {saving ? "Saving…" : editing ? "Save changes" : "Create designation"}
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
      <ConfirmDialog
        open={toDelete !== null}
        title="Delete designation?"
        message={`"${toDelete?.title ?? ""}" will be removed. Designations that are in use cannot be deleted.`}
        confirmLabel="Delete"
        danger
        busy={saving}
        onConfirm={confirmDelete}
        onCancel={() => setToDelete(null)}
      />
    </>
  );
}
