"use client";

import { useCallback, useState, type FormEvent } from "react";
import { useAuth } from "@/components/auth-provider";
import { DataTable, type Column } from "@/components/data-table";
import { useToast } from "@/components/toast";
import { Button, Card, ErrorAlert, Field, PageHeader, Spinner, StatusBadge, inputClass } from "@/components/ui";
import { ApiError, api, type Asset, type AssetAssignment, type AssetStatus } from "@/lib/api";
import { isHrOrAdmin } from "@/lib/auth";
import { fullName, useDebounced, usePaged, useQuery } from "@/lib/hooks";

const money = (value: number) => value.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const EDITABLE_STATUSES: AssetStatus[] = ["Available", "InRepair", "Retired"];

function validateCost(raw: string): string | null {
  if (!/^\d+(\.\d{1,2})?$/.test(raw.trim())) return "Cost must be a non-negative number with at most 2 decimals.";
  return null;
}

function CreateAsset({ onCreated }: { onCreated: () => void }) {
  const toast = useToast();
  const empty = { tag: "", name: "", category: "", serialNumber: "", purchaseDate: "", purchaseCost: "0" };
  const [form, setForm] = useState(empty);
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [saving, setSaving] = useState(false);
  const set = (key: keyof typeof form) => (value: string) => setForm((f) => ({ ...f, [key]: value }));

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const next: Record<string, string> = {};
    if (form.tag.trim() === "") next.tag = "Tag is required.";
    if (form.name.trim() === "") next.name = "Name is required.";
    const costError = validateCost(form.purchaseCost);
    if (costError) next.purchaseCost = costError;
    setErrors(next);
    if (Object.keys(next).length > 0) return;
    setSaving(true);
    try {
      await api.createAsset({
        tag: form.tag.trim(),
        name: form.name.trim(),
        category: form.category.trim() || null,
        serialNumber: form.serialNumber.trim() || null,
        purchaseDate: form.purchaseDate || null,
        purchaseCost: Number(form.purchaseCost),
      });
      toast.success("Asset created.");
      setForm(empty);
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
    <Card title="New asset">
      <form onSubmit={onSubmit} noValidate className="space-y-4">
        {input("as-tag", "Tag", "tag")}
        {input("as-name", "Name", "name")}
        {input("as-cat", "Category", "category")}
        {input("as-serial", "Serial number", "serialNumber")}
        {input("as-date", "Purchase date", "purchaseDate", "date")}
        {input("as-cost", "Purchase cost", "purchaseCost")}
        <Button type="submit" disabled={saving}>
          {saving ? "Creating…" : "Create asset"}
        </Button>
      </form>
    </Card>
  );
}

function AssetDetail({ assetId, canEdit, onChanged }: { assetId: string; canEdit: boolean; onChanged: () => void }) {
  const toast = useToast();
  const fetcher = useCallback(() => api.getAssetWithEtag(assetId), [assetId]);
  const query = useQuery(fetcher);
  const employees = useQuery(api.listEmployees);
  const historyLoad = useCallback((page: number, pageSize: number) => api.listAssetAssignments(assetId, page, pageSize), [assetId]);
  const history = usePaged(historyLoad, assetId, 10);
  const [assignee, setAssignee] = useState("");
  const [notes, setNotes] = useState("");
  const [busy, setBusy] = useState(false);
  const [stale, setStale] = useState(false);
  const [edit, setEdit] = useState<{ name: string; category: string; serialNumber: string; purchaseDate: string; purchaseCost: string; status: string } | null>(null);

  const loaded = query.data;
  const asset = loaded?.asset;
  const employeeName = (id: string) => fullName(employees.data?.find((e) => e.id === id));

  function refresh() {
    setStale(false);
    setEdit(null);
    query.reload();
    history.reload();
    onChanged();
  }

  async function run(action: () => Promise<unknown>, message: string) {
    setBusy(true);
    try {
      await action();
      toast.success(message);
      refresh();
    } catch (cause) {
      toast.error(cause);
      if (cause instanceof ApiError && cause.status === 412) setStale(true);
    } finally {
      setBusy(false);
    }
  }

  function startEdit(a: Asset) {
    setEdit({ name: a.name, category: a.category ?? "", serialNumber: a.serialNumber ?? "", purchaseDate: a.purchaseDate ?? "", purchaseCost: String(a.purchaseCost), status: a.status });
  }

  function saveEdit(event: FormEvent) {
    event.preventDefault();
    if (!edit || !loaded) return;
    if (edit.name.trim() === "") return toast.error(new Error("Name is required."));
    const costError = validateCost(edit.purchaseCost);
    if (costError) return toast.error(new Error(costError));
    void run(
      () =>
        api.updateAsset(
          assetId,
          { name: edit.name.trim(), category: edit.category.trim() || null, serialNumber: edit.serialNumber.trim() || null, purchaseDate: edit.purchaseDate || null, purchaseCost: Number(edit.purchaseCost), status: edit.status as AssetStatus },
          loaded.etag,
        ),
      "Asset updated.",
    );
  }

  const columns: Column<AssetAssignment>[] = [
    { key: "employee", header: "Employee", render: (a) => employeeName(a.employeeId) },
    { key: "assigned", header: "Assigned", render: (a) => a.assignedAt.slice(0, 10), sortValue: (a) => a.assignedAt },
    { key: "returned", header: "Returned", render: (a) => (a.returnedAt ? a.returnedAt.slice(0, 10) : "—") },
    { key: "notes", header: "Notes", render: (a) => a.notes || "—" },
  ];

  return (
    <Card title={asset ? `${asset.tag} — ${asset.name}` : "Asset"}>
      {query.loading && !asset && <Spinner />}
      {query.error && <ErrorAlert error={query.error} onRetry={query.reload} />}
      {stale && (
        <div role="alert" className="mb-4 flex flex-wrap items-center justify-between gap-3 rounded-lg border border-amber-300 bg-amber-50 p-3 text-sm text-amber-900">
          <span>This asset was changed by someone else. Reload to get the latest version.</span>
          <Button variant="secondary" onClick={refresh}>
            Reload
          </Button>
        </div>
      )}
      {asset && (
        <div className="space-y-6">
          <div className="flex flex-wrap items-center gap-3 text-sm text-slate-700">
            <StatusBadge status={asset.status} />
            <span>Cost {money(asset.purchaseCost)}</span>
            {canEdit && asset.status === "Assigned" && (
              <Button variant="secondary" disabled={busy} onClick={() => run(() => api.returnAsset(assetId), "Asset returned.")}>
                Return asset
              </Button>
            )}
            {canEdit && asset.status !== "Assigned" && !edit && (
              <Button variant="secondary" onClick={() => startEdit(asset)}>
                Edit
              </Button>
            )}
          </div>
          {canEdit && edit && (
            <form onSubmit={saveEdit} noValidate className="grid gap-4 sm:grid-cols-2">
              <Field label="Name" htmlFor="ae-name">
                <input id="ae-name" className={inputClass} value={edit.name} onChange={(e) => setEdit({ ...edit, name: e.target.value })} />
              </Field>
              <Field label="Status" htmlFor="ae-status">
                <select id="ae-status" className={inputClass} value={edit.status} onChange={(e) => setEdit({ ...edit, status: e.target.value })}>
                  {EDITABLE_STATUSES.map((s) => (
                    <option key={s} value={s}>
                      {s}
                    </option>
                  ))}
                </select>
              </Field>
              <Field label="Category" htmlFor="ae-cat">
                <input id="ae-cat" className={inputClass} value={edit.category} onChange={(e) => setEdit({ ...edit, category: e.target.value })} />
              </Field>
              <Field label="Serial number" htmlFor="ae-serial">
                <input id="ae-serial" className={inputClass} value={edit.serialNumber} onChange={(e) => setEdit({ ...edit, serialNumber: e.target.value })} />
              </Field>
              <Field label="Purchase date" htmlFor="ae-date">
                <input id="ae-date" type="date" className={inputClass} value={edit.purchaseDate} onChange={(e) => setEdit({ ...edit, purchaseDate: e.target.value })} />
              </Field>
              <Field label="Purchase cost" htmlFor="ae-cost">
                <input id="ae-cost" inputMode="decimal" className={inputClass} value={edit.purchaseCost} onChange={(e) => setEdit({ ...edit, purchaseCost: e.target.value })} />
              </Field>
              <div className="flex gap-2 sm:col-span-2">
                <Button type="submit" disabled={busy}>
                  Save changes
                </Button>
                <Button type="button" variant="secondary" onClick={() => setEdit(null)}>
                  Cancel
                </Button>
              </div>
            </form>
          )}
          {canEdit && asset.status === "Available" && (
            <form
              noValidate
              className="grid gap-4 sm:grid-cols-3"
              onSubmit={(event) => {
                event.preventDefault();
                if (assignee === "") return toast.error(new Error("Select an employee to assign this asset to."));
                void run(() => api.assignAsset(assetId, assignee, notes.trim() || null), "Asset assigned.").then(() => {
                  setAssignee("");
                  setNotes("");
                });
              }}
            >
              <Field label="Assign to" htmlFor="aa-employee">
                <select id="aa-employee" className={inputClass} value={assignee} onChange={(e) => setAssignee(e.target.value)}>
                  <option value="">Select an employee…</option>
                  {employees.data?.map((m) => (
                    <option key={m.id} value={m.id}>
                      {fullName(m)} ({m.code})
                    </option>
                  ))}
                </select>
              </Field>
              <Field label="Notes (optional)" htmlFor="aa-notes">
                <input id="aa-notes" className={inputClass} value={notes} onChange={(e) => setNotes(e.target.value)} />
              </Field>
              <div className="flex items-end">
                <Button type="submit" disabled={busy}>
                  Assign
                </Button>
              </div>
            </form>
          )}
          <div>
            <h3 className="mb-2 text-sm font-semibold text-slate-700">Assignment history</h3>
            <DataTable caption="Assignment history" columns={columns} rows={history.rows} rowKey={(a) => a.id} loading={history.loading} error={history.error} onRetry={history.reload} emptyMessage="This asset has never been assigned." paging={history.paging} />
          </div>
        </div>
      )}
    </Card>
  );
}

export default function AssetsPage() {
  const { role } = useAuth();
  const canEdit = isHrOrAdmin(role);
  const [search, setSearch] = useState("");
  const [status, setStatus] = useState("");
  const [category, setCategory] = useState("");
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const debouncedSearch = useDebounced(search.trim());
  const debouncedCategory = useDebounced(category.trim());
  const load = useCallback((page: number, pageSize: number) => api.listAssets({ search: debouncedSearch, status, category: debouncedCategory, page, pageSize }), [debouncedSearch, status, debouncedCategory]);
  const list = usePaged(load, `${debouncedSearch}|${status}|${debouncedCategory}`);

  const columns: Column<Asset>[] = [
    { key: "tag", header: "Tag", sortValue: (a) => a.tag, render: (a) => (
      <button type="button" className="font-medium text-indigo-600 hover:underline" onClick={() => setSelectedId(a.id)}>
        {a.tag}
      </button>
    ) },
    { key: "name", header: "Name", render: (a) => a.name, sortValue: (a) => a.name },
    { key: "category", header: "Category", render: (a) => a.category || "—" },
    { key: "cost", header: "Cost", render: (a) => money(a.purchaseCost), sortValue: (a) => a.purchaseCost },
    { key: "status", header: "Status", render: (a) => <StatusBadge status={a.status} /> },
  ];

  return (
    <>
      <PageHeader title="Assets" />
      <div className="grid gap-6 xl:grid-cols-3">
        <div className="space-y-6 xl:col-span-2">
          <Card title="Inventory">
            <div className="mb-4 grid gap-3 sm:grid-cols-3">
              <Field label="Search" htmlFor="asf-search">
                <input id="asf-search" type="search" className={inputClass} value={search} onChange={(e) => setSearch(e.target.value)} />
              </Field>
              <Field label="Status" htmlFor="asf-status">
                <select id="asf-status" className={inputClass} value={status} onChange={(e) => setStatus(e.target.value)}>
                  <option value="">Any status</option>
                  <option value="Available">Available</option>
                  <option value="Assigned">Assigned</option>
                  <option value="InRepair">In repair</option>
                  <option value="Retired">Retired</option>
                </select>
              </Field>
              <Field label="Category" htmlFor="asf-cat">
                <input id="asf-cat" className={inputClass} value={category} onChange={(e) => setCategory(e.target.value)} />
              </Field>
            </div>
            <DataTable caption="Assets" columns={columns} rows={list.rows} rowKey={(a) => a.id} loading={list.loading} error={list.error} onRetry={list.reload} emptyMessage="No assets match these filters." paging={list.paging} />
          </Card>
          {selectedId && <AssetDetail key={selectedId} assetId={selectedId} canEdit={canEdit} onChanged={list.reload} />}
        </div>
        {canEdit && <CreateAsset onCreated={list.reload} />}
      </div>
    </>
  );
}
