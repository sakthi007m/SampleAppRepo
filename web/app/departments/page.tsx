"use client";

import { useState, type FormEvent } from "react";
import { api, type Department } from "@/lib/api";
import { useQuery } from "@/lib/hooks";
import { useAuth } from "@/components/auth-provider";
import { ConfirmDialog } from "@/components/confirm-dialog";
import { useToast } from "@/components/toast";
import { Button, Card, EmptyState, ErrorAlert, Field, PageHeader, Spinner, Table, cellClass, inputClass } from "@/components/ui";
import { isHrOrAdmin } from "@/lib/auth";

export default function DepartmentsPage() {
  const toast = useToast();
  const { role } = useAuth();
  const canEdit = isHrOrAdmin(role);
  const { data, error, loading, reload } = useQuery(api.listDepartments);
  const [editing, setEditing] = useState<Department | null>(null);
  const [name, setName] = useState("");
  const [description, setDescription] = useState("");
  const [nameError, setNameError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [toDelete, setToDelete] = useState<Department | null>(null);

  function startEdit(d: Department | null) {
    setEditing(d);
    setName(d?.name ?? "");
    setDescription(d?.description ?? "");
    setNameError(null);
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const trimmed = name.trim();
    if (trimmed === "") return setNameError("Name is required.");
    if (trimmed.length > 200) return setNameError("Name must be 200 characters or fewer.");
    setNameError(null);
    setSaving(true);
    try {
      const input = { name: trimmed, description: description.trim() || null };
      if (editing) await api.updateDepartment(editing.id, input);
      else await api.createDepartment(input);
      toast.success(`Department "${trimmed}" ${editing ? "updated" : "created"}.`);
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
      await api.deleteDepartment(toDelete.id);
      toast.success(`Department "${toDelete.name}" deleted.`);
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
      <PageHeader title="Departments" />
      <div className="grid gap-6 lg:grid-cols-3">
        <Card title="All departments" className={canEdit ? "lg:col-span-2" : "lg:col-span-3"}>
          {loading && <Spinner />}
          {error && <ErrorAlert error={error} onRetry={reload} />}
          {data && data.length === 0 && <EmptyState message="No departments yet. Create the first one." />}
          {data && data.length > 0 && (
            <Table headers={canEdit ? ["Name", "Description", "Actions"] : ["Name", "Description"]}>
              {data.map((d) => (
                <tr key={d.id}>
                  <td className={`${cellClass} font-medium`}>{d.name}</td>
                  <td className={cellClass}>{d.description || "—"}</td>
                  {canEdit && (
                    <td className={`${cellClass} space-x-2 whitespace-nowrap`}>
                      <Button variant="secondary" onClick={() => startEdit(d)} aria-label={`Edit ${d.name}`}>
                        Edit
                      </Button>
                      <Button variant="danger" onClick={() => setToDelete(d)} aria-label={`Delete ${d.name}`}>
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
          <Card title={editing ? "Edit department" : "New department"}>
            <form onSubmit={onSubmit} noValidate className="space-y-4">
              <Field label="Name" htmlFor="dept-name" error={nameError}>
                <input id="dept-name" className={inputClass} value={name} maxLength={200} onChange={(e) => setName(e.target.value)} aria-invalid={nameError !== null} aria-describedby={nameError ? "dept-name-error" : undefined} />
              </Field>
              <Field label="Description" htmlFor="dept-desc">
                <textarea id="dept-desc" className={inputClass} rows={3} value={description} onChange={(e) => setDescription(e.target.value)} />
              </Field>
              <div className="flex gap-2">
                <Button type="submit" disabled={saving}>
                  {saving ? "Saving…" : editing ? "Save changes" : "Create department"}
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
        title="Delete department?"
        message={`"${toDelete?.name ?? ""}" will be removed. Departments that still have employees cannot be deleted.`}
        confirmLabel="Delete"
        danger
        busy={saving}
        onConfirm={confirmDelete}
        onCancel={() => setToDelete(null)}
      />
    </>
  );
}
