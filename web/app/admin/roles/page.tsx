"use client";

import { useCallback, useState, type FormEvent } from "react";
import { useAuth } from "@/components/auth-provider";
import { ConfirmDialog } from "@/components/confirm-dialog";
import { useToast } from "@/components/toast";
import { Button, Card, EmptyState, ErrorAlert, Field, PageHeader, Spinner, Table, cellClass, inputClass } from "@/components/ui";
import { api } from "@/lib/api";
import { useQuery } from "@/lib/hooks";

interface RoleRow {
  id: string;
  name: string;
  isSystemRole: boolean;
  permissionCodes: string[];
}

function groupByCategory(codes: string[]): Record<string, string[]> {
  const groups: Record<string, string[]> = {};
  for (const code of codes) {
    const category = code.split(".")[0];
    (groups[category] ??= []).push(code);
  }
  return groups;
}

export default function RolesAndPermissionsPage() {
  const { can, session } = useAuth();
  const toast = useToast();
  const tenantId = session?.tenantId;

  const fetchPermissions = useCallback(() => api.listPermissions(), []);
  const permissions = useQuery(fetchPermissions);

  const fetchRoles = useCallback(() => (tenantId ? api.listRoles(tenantId) : Promise.resolve([])), [tenantId]);
  const roles = useQuery(fetchRoles);

  const [editingRoleId, setEditingRoleId] = useState<string | null>(null);
  const [draftName, setDraftName] = useState("");
  const [draftCodes, setDraftCodes] = useState<Set<string>>(new Set());
  const [nameError, setNameError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [toDelete, setToDelete] = useState<RoleRow | null>(null);

  if (!can("admin.roles")) {
    return (
      <>
        <PageHeader title="Roles & permissions" />
        <EmptyState message="Managing roles and permissions is available to users with the admin.roles permission only." />
      </>
    );
  }

  function startCreate() {
    setEditingRoleId("new");
    setDraftName("");
    setDraftCodes(new Set());
    setNameError(null);
  }

  function startEdit(role: RoleRow) {
    setEditingRoleId(role.id);
    setDraftName(role.name);
    setDraftCodes(new Set(role.permissionCodes));
    setNameError(null);
  }

  function cancelEdit() {
    setEditingRoleId(null);
  }

  function toggleCode(code: string) {
    setDraftCodes((prev) => {
      const next = new Set(prev);
      if (next.has(code)) next.delete(code);
      else next.add(code);
      return next;
    });
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    if (!tenantId || !editingRoleId) return;
    const trimmed = draftName.trim();
    if (editingRoleId === "new" && trimmed === "") {
      setNameError("Name is required.");
      return;
    }
    setNameError(null);
    setSaving(true);
    try {
      if (editingRoleId === "new") {
        await api.createRole(tenantId, { name: trimmed, permissionCodes: Array.from(draftCodes) });
        toast.success(`Role "${trimmed}" created.`);
      } else {
        await api.updateRole(tenantId, editingRoleId, { name: trimmed, permissionCodes: Array.from(draftCodes) });
        toast.success(`Role "${trimmed}" updated.`);
      }
      setEditingRoleId(null);
      roles.reload();
    } catch (cause) {
      toast.error(cause);
    } finally {
      setSaving(false);
    }
  }

  async function confirmDelete() {
    if (!tenantId || !toDelete) return;
    setSaving(true);
    try {
      await api.deleteRole(tenantId, toDelete.id);
      toast.success(`Role "${toDelete.name}" deleted.`);
      roles.reload();
    } catch (cause) {
      toast.error(cause);
    } finally {
      setSaving(false);
      setToDelete(null);
    }
  }

  const catalog = permissions.data ?? [];
  const grouped = groupByCategory(catalog.map((p) => p.code));

  return (
    <>
      <PageHeader title="Roles & permissions" subtitle="Create custom roles and choose which permissions each role grants." />
      <div className="grid gap-6 lg:grid-cols-3">
        <Card title="Roles" className={editingRoleId ? "lg:col-span-2" : "lg:col-span-3"}>
          {roles.loading && <Spinner />}
          {roles.error && <ErrorAlert error={roles.error} onRetry={roles.reload} />}
          {roles.data && roles.data.length > 0 && (
            <Table headers={["Role", "Type", "Permissions", "Actions"]}>
              {roles.data.map((r) => (
                <tr key={r.id}>
                  <td className={`${cellClass} font-medium`}>{r.name}</td>
                  <td className={cellClass}>{r.isSystemRole ? "Built-in" : "Custom"}</td>
                  <td className={cellClass}>{r.permissionCodes.length}</td>
                  <td className={`${cellClass} space-x-2 whitespace-nowrap`}>
                    <Button variant="secondary" onClick={() => startEdit(r)} aria-label={`Edit ${r.name}`}>
                      {r.isSystemRole ? "Edit permissions" : "Edit"}
                    </Button>
                    {!r.isSystemRole && (
                      <Button variant="danger" onClick={() => setToDelete(r)} aria-label={`Delete ${r.name}`}>
                        Delete
                      </Button>
                    )}
                  </td>
                </tr>
              ))}
            </Table>
          )}
          <div className="mt-4">
            <Button onClick={startCreate} disabled={editingRoleId !== null}>
              New custom role
            </Button>
          </div>
        </Card>

        {editingRoleId && (
          <Card title={editingRoleId === "new" ? "New role" : "Edit role"}>
            <form onSubmit={onSubmit} noValidate className="space-y-4">
              <Field label="Name" htmlFor="role-name" error={nameError}>
                <input
                  id="role-name"
                  className={inputClass}
                  value={draftName}
                  maxLength={100}
                  disabled={editingRoleId !== "new" && roles.data?.find((r) => r.id === editingRoleId)?.isSystemRole}
                  onChange={(e) => setDraftName(e.target.value)}
                  aria-invalid={nameError !== null}
                />
              </Field>
              <fieldset className="space-y-3">
                <legend className="text-sm font-medium text-slate-700">Permissions</legend>
                {Object.entries(grouped).map(([category, codes]) => (
                  <div key={category}>
                    <p className="mb-1 text-xs font-semibold tracking-wide text-slate-400 uppercase">{category}</p>
                    <div className="grid grid-cols-1 gap-1 sm:grid-cols-2">
                      {codes.map((code) => {
                        const entry = catalog.find((p) => p.code === code);
                        return (
                          <label key={code} className="flex items-center gap-2 text-sm text-slate-700">
                            <input
                              type="checkbox"
                              checked={draftCodes.has(code)}
                              onChange={() => toggleCode(code)}
                              className="h-4 w-4 rounded border-slate-300"
                            />
                            <span title={entry?.description ?? code}>{code}</span>
                          </label>
                        );
                      })}
                    </div>
                  </div>
                ))}
              </fieldset>
              <div className="flex gap-2">
                <Button type="submit" disabled={saving}>
                  {saving ? "Saving…" : "Save"}
                </Button>
                <Button type="button" variant="secondary" onClick={cancelEdit}>
                  Cancel
                </Button>
              </div>
            </form>
          </Card>
        )}
      </div>
      <ConfirmDialog
        open={toDelete !== null}
        title="Delete role?"
        message={`"${toDelete?.name ?? ""}" will be removed. Roles still assigned to a user cannot be deleted.`}
        confirmLabel="Delete"
        danger
        busy={saving}
        onConfirm={confirmDelete}
        onCancel={() => setToDelete(null)}
      />
    </>
  );
}
