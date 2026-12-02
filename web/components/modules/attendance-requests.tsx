"use client";

import { useState, type FormEvent } from "react";
import { describeError } from "@/lib/api";
import { useToast } from "@/components/toast";
import { Button, Card, EmptyState, ErrorAlert, Field, Spinner, StatusBadge, Table, cellClass, inputClass } from "@/components/ui";
import { attendanceApi, type CorrectionRequest, type Holiday } from "@/lib/modules/attendance";
import { formatDate, formatDateTime, todayIso } from "@/lib/modules/format";
import { useDepsQuery } from "@/lib/modules/use-module-query";
import { Dialog, FormErrors, Pager, type EmployeeContext } from "./shared";

function toIsoOrNull(local: string): string | null {
  return local === "" ? null : new Date(local).toISOString();
}

function CorrectionRows({ rows, ctx, actions }: { rows: CorrectionRequest[]; ctx: EmployeeContext; actions?: (c: CorrectionRequest) => React.ReactNode }) {
  if (rows.length === 0) return <EmptyState message="No correction requests." />;
  return (
    <Table headers={["Date", "Employee", "Requested in", "Requested out", "Reason", "Status", ...(actions ? ["Actions"] : [])]}>
      {rows.map((c) => (
        <tr key={c.id}>
          <td className={cellClass}>{formatDate(c.date)}</td>
          <td className={cellClass}>{ctx.nameOf(c.employeeId)}</td>
          <td className={cellClass}>{c.requestedCheckIn ? formatDateTime(c.requestedCheckIn) : "—"}</td>
          <td className={cellClass}>{c.requestedCheckOut ? formatDateTime(c.requestedCheckOut) : "—"}</td>
          <td className={`${cellClass} max-w-56`}>{c.reason}</td>
          <td className={cellClass}>
            <StatusBadge status={c.status} />
            {c.reviewNote && <p className="mt-1 max-w-48 text-xs text-slate-500">Note: {c.reviewNote}</p>}
            {c.reviewerId && <p className="text-xs text-slate-500">by {ctx.nameOf(c.reviewerId)}</p>}
          </td>
          {actions && <td className={cellClass}>{actions(c)}</td>}
        </tr>
      ))}
    </Table>
  );
}

export function MyCorrections({ ctx, employeeId }: { ctx: EmployeeContext; employeeId: string }) {
  const toast = useToast();
  const [date, setDate] = useState(todayIso());
  const [checkIn, setCheckIn] = useState("");
  const [checkOut, setCheckOut] = useState("");
  const [reason, setReason] = useState("");
  const [errors, setErrors] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);
  const [page, setPage] = useState(1);
  const list = useDepsQuery(() => attendanceApi.corrections(employeeId, "", page, 10), [employeeId, page]);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const problems: string[] = [];
    if (date === "") problems.push("Choose the date to correct.");
    else if (date > todayIso()) problems.push("The date cannot be in the future.");
    if (checkIn === "" && checkOut === "") problems.push("Enter a requested check-in, check-out, or both.");
    if (checkIn !== "" && checkOut !== "" && new Date(checkOut) <= new Date(checkIn)) problems.push("Check-out must be after check-in.");
    if (reason.trim() === "") problems.push("A reason is required.");
    if (reason.length > 1000) problems.push("The reason cannot exceed 1000 characters.");
    setErrors(problems);
    if (problems.length > 0) return;
    setBusy(true);
    try {
      await attendanceApi.requestCorrection({
        employeeId,
        date,
        requestedCheckIn: toIsoOrNull(checkIn),
        requestedCheckOut: toIsoOrNull(checkOut),
        reason: reason.trim(),
      });
      toast.success("Correction request submitted.");
      setCheckIn("");
      setCheckOut("");
      setReason("");
      list.reload();
    } catch (cause) {
      const d = describeError(cause);
      setErrors([d.detail ?? d.title]);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="space-y-6">
      <Card title="Request a correction">
        <form onSubmit={onSubmit} noValidate className="grid gap-4 sm:grid-cols-2">
          <Field label="Date" htmlFor="cr-date">
            <input id="cr-date" type="date" max={todayIso()} className={inputClass} value={date} onChange={(e) => setDate(e.target.value)} />
          </Field>
          <div />
          <Field label="Requested check-in" htmlFor="cr-in">
            <input id="cr-in" type="datetime-local" className={inputClass} value={checkIn} onChange={(e) => setCheckIn(e.target.value)} />
          </Field>
          <Field label="Requested check-out" htmlFor="cr-out">
            <input id="cr-out" type="datetime-local" className={inputClass} value={checkOut} onChange={(e) => setCheckOut(e.target.value)} />
          </Field>
          <div className="sm:col-span-2">
            <Field label="Reason" htmlFor="cr-reason">
              <textarea id="cr-reason" rows={3} maxLength={1000} className={inputClass} value={reason} onChange={(e) => setReason(e.target.value)} />
            </Field>
          </div>
          <div className="sm:col-span-2">
            <FormErrors errors={errors} />
            <Button type="submit" disabled={busy}>
              {busy ? "Submitting…" : "Submit request"}
            </Button>
          </div>
        </form>
      </Card>
      <Card title="My correction requests">
        {list.loading && !list.data && <Spinner />}
        {list.error && <ErrorAlert error={list.error} onRetry={list.reload} />}
        {list.data && (
          <>
            <CorrectionRows rows={list.data.items} ctx={ctx} />
            <Pager page={list.data.page} pageSize={list.data.pageSize} total={list.data.total} onPage={setPage} />
          </>
        )}
      </Card>
    </div>
  );
}

function RejectDialog({ request, onClose, onSubmit }: { request: CorrectionRequest; onClose: () => void; onSubmit: (note: string) => Promise<void> }) {
  const [note, setNote] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function submit(event: FormEvent) {
    event.preventDefault();
    const text = note.trim();
    if (text === "") return setError("A note is required to reject a request.");
    if (text.length > 1000) return setError("The note cannot exceed 1000 characters.");
    setBusy(true);
    await onSubmit(text);
    setBusy(false);
  }

  return (
    <Dialog open title={`Reject correction for ${formatDate(request.date)}`} onClose={onClose}>
      <form onSubmit={submit} noValidate className="space-y-3">
        <Field label="Note" htmlFor="rej-note" error={error}>
          <textarea id="rej-note" rows={3} maxLength={1000} className={inputClass} value={note} onChange={(e) => setNote(e.target.value)} />
        </Field>
        <div className="flex justify-end gap-2">
          <Button variant="secondary" onClick={onClose}>
            Cancel
          </Button>
          <Button type="submit" disabled={busy}>
            {busy ? "Rejecting…" : "Reject"}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}

export function CorrectionApprovals({ ctx }: { ctx: EmployeeContext }) {
  const toast = useToast();
  const [status, setStatus] = useState("Pending");
  const [page, setPage] = useState(1);
  const [rejecting, setRejecting] = useState<CorrectionRequest | null>(null);
  const [busyId, setBusyId] = useState<string | null>(null);
  const list = useDepsQuery(() => attendanceApi.corrections("", status, page, 20), [status, page]);

  async function approve(c: CorrectionRequest) {
    if (!ctx.actingId) return;
    setBusyId(c.id);
    try {
      await attendanceApi.approveCorrection(c.id, ctx.actingId, null);
      toast.success("Correction approved and applied.");
      list.reload();
    } catch (cause) {
      toast.error(cause);
    } finally {
      setBusyId(null);
    }
  }

  async function reject(c: CorrectionRequest, note: string) {
    if (!ctx.actingId) return;
    try {
      await attendanceApi.rejectCorrection(c.id, ctx.actingId, note);
      toast.success("Correction rejected.");
      setRejecting(null);
      list.reload();
    } catch (cause) {
      toast.error(cause);
    }
  }

  return (
    <Card title="Correction approvals">
      <p className="mb-3 text-sm text-slate-500">You cannot review your own request; the API answers 409 if you try.</p>
      <div className="mb-4 max-w-xs">
        <Field label="Status" htmlFor="appr-status">
          <select id="appr-status" className={inputClass} value={status} onChange={(e) => { setStatus(e.target.value); setPage(1); }}>
            {["Pending", "Approved", "Rejected", ""].map((s) => (
              <option key={s} value={s}>
                {s || "All"}
              </option>
            ))}
          </select>
        </Field>
      </div>
      {list.loading && !list.data && <Spinner />}
      {list.error && <ErrorAlert error={list.error} onRetry={list.reload} />}
      {list.data && (
        <>
          <CorrectionRows
            rows={list.data.items}
            ctx={ctx}
            actions={(c) =>
              c.status === "Pending" ? (
                <div className="flex gap-2">
                  <Button disabled={busyId === c.id || !ctx.actingId} onClick={() => approve(c)}>
                    Approve
                  </Button>
                  <Button variant="secondary" disabled={!ctx.actingId} onClick={() => setRejecting(c)}>
                    Reject
                  </Button>
                </div>
              ) : (
                "—"
              )
            }
          />
          <Pager page={list.data.page} pageSize={list.data.pageSize} total={list.data.total} onPage={setPage} />
        </>
      )}
      {rejecting && <RejectDialog request={rejecting} onClose={() => setRejecting(null)} onSubmit={(note) => reject(rejecting, note)} />}
    </Card>
  );
}

export function HolidaysPanel() {
  const toast = useToast();
  const [year, setYear] = useState(new Date().getFullYear());
  const [date, setDate] = useState("");
  const [name, setName] = useState("");
  const [location, setLocation] = useState("");
  const [errors, setErrors] = useState<string[]>([]);
  const list = useDepsQuery(() => attendanceApi.holidays(year), [year]);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const problems: string[] = [];
    if (date === "") problems.push("Choose a date.");
    if (name.trim() === "" || name.length > 200) problems.push("Name is required (max 200 characters).");
    if (location.length > 100) problems.push("Location cannot exceed 100 characters.");
    setErrors(problems);
    if (problems.length > 0) return;
    try {
      await attendanceApi.createHoliday({ date, name: name.trim(), location: location.trim() || null });
      toast.success("Holiday added.");
      setDate("");
      setName("");
      setLocation("");
      list.reload();
    } catch (cause) {
      const d = describeError(cause);
      setErrors([d.detail ?? d.title]);
    }
  }

  async function remove(h: Holiday) {
    if (!window.confirm(`Delete the holiday "${h.name}" on ${formatDate(h.date)}?`)) return;
    try {
      await attendanceApi.deleteHoliday(h.id);
      toast.success("Holiday deleted.");
      list.reload();
    } catch (cause) {
      toast.error(cause);
    }
  }

  return (
    <div className="space-y-6">
      <Card title="Holidays">
        <div className="mb-4 max-w-40">
          <Field label="Year" htmlFor="hol-year">
            <input id="hol-year" type="number" min={2000} max={2100} className={inputClass} value={year} onChange={(e) => setYear(Number(e.target.value) || new Date().getFullYear())} />
          </Field>
        </div>
        {list.loading && !list.data && <Spinner />}
        {list.error && <ErrorAlert error={list.error} onRetry={list.reload} />}
        {list.data &&
          (list.data.length === 0 ? (
            <EmptyState message={`No holidays for ${year}.`} />
          ) : (
            <Table headers={["Date", "Name", "Location", "Actions"]}>
              {list.data.map((h) => (
                <tr key={h.id}>
                  <td className={cellClass}>{formatDate(h.date)}</td>
                  <td className={cellClass}>{h.name}</td>
                  <td className={cellClass}>{h.location ?? "All locations"}</td>
                  <td className={cellClass}>
                    <Button variant="secondary" onClick={() => remove(h)} aria-label={`Delete ${h.name}`}>
                      Delete
                    </Button>
                  </td>
                </tr>
              ))}
            </Table>
          ))}
      </Card>
      <Card title="Add a holiday (HR/Admin)">
        <form onSubmit={onSubmit} noValidate className="grid gap-4 sm:grid-cols-3">
          <Field label="Date" htmlFor="hol-date">
            <input id="hol-date" type="date" className={inputClass} value={date} onChange={(e) => setDate(e.target.value)} />
          </Field>
          <Field label="Name" htmlFor="hol-name">
            <input id="hol-name" maxLength={200} className={inputClass} value={name} onChange={(e) => setName(e.target.value)} />
          </Field>
          <Field label="Location (optional)" htmlFor="hol-loc">
            <input id="hol-loc" maxLength={100} className={inputClass} value={location} onChange={(e) => setLocation(e.target.value)} />
          </Field>
          <div className="sm:col-span-3">
            <FormErrors errors={errors} />
            <Button type="submit">Add holiday</Button>
          </div>
        </form>
      </Card>
    </div>
  );
}
