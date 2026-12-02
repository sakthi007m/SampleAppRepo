"use client";

import { useState, type FormEvent } from "react";
import { describeError } from "@/lib/api";
import { useToast } from "@/components/toast";
import { Button, Card, EmptyState, ErrorAlert, Field, Spinner, StatusBadge, Table, cellClass, inputClass } from "@/components/ui";
import { attendanceApi, attendanceStatuses, type AttendanceDay, type AttendanceStatus } from "@/lib/modules/attendance";
import { formatDate, formatDuration, formatHours, formatTime, monthStartIso, todayIso } from "@/lib/modules/format";
import { useDepsQuery, useNow } from "@/lib/modules/use-module-query";
import { FormErrors, Pager } from "./shared";

export function CheckInCard({ employeeId }: { employeeId: string }) {
  const toast = useToast();
  const now = useNow();
  const today = useDepsQuery(() => attendanceApi.daily(employeeId), [employeeId]);
  const [busy, setBusy] = useState(false);
  const record = today.data;
  const open = record?.isOpen === true;
  const completed = record !== null && record !== undefined && !record.isOpen;

  async function act(kind: "in" | "out") {
    setBusy(true);
    try {
      if (kind === "in") await attendanceApi.checkIn(employeeId);
      else await attendanceApi.checkOut(employeeId);
      toast.success(kind === "in" ? "Checked in." : "Checked out.");
      today.reload();
    } catch (cause) {
      toast.error(cause);
    } finally {
      setBusy(false);
    }
  }

  const elapsed = open && record?.checkIn ? (now - new Date(record.checkIn).getTime()) / 1000 : null;

  return (
    <Card title="My attendance today">
      {today.loading && !record && <Spinner />}
      {today.error && <ErrorAlert error={today.error} onRetry={today.reload} />}
      {!today.error && (!today.loading || record !== undefined) && (
        <div className="flex flex-wrap items-center justify-between gap-4">
          <div aria-live="polite">
            <p className="text-sm text-slate-600">
              Status:{" "}
              <strong className="text-slate-900">
                {open ? "Checked in" : completed ? "Day complete" : "Not checked in"}
              </strong>
            </p>
            {record?.checkIn && <p className="text-sm text-slate-600">In: {formatTime(record.checkIn)}</p>}
            {record?.checkOut && <p className="text-sm text-slate-600">Out: {formatTime(record.checkOut)}</p>}
            {elapsed !== null && (
              <p className="mt-1 font-mono text-2xl text-slate-900" aria-label="Elapsed time">
                {formatDuration(elapsed)}
              </p>
            )}
            {completed && (
              <p className="mt-1 text-sm text-slate-600">
                Worked {formatHours(record?.workingHours)} h · overtime {formatHours(record?.overtimeHours)} h
              </p>
            )}
          </div>
          <div className="flex gap-2">
            <Button disabled={busy || open} onClick={() => act("in")}>
              Check in
            </Button>
            <Button variant="secondary" disabled={busy || !open} onClick={() => act("out")}>
              Check out
            </Button>
          </div>
        </div>
      )}
    </Card>
  );
}

function DayTable({ rows }: { rows: AttendanceDay[] }) {
  if (rows.length === 0) return <EmptyState message="No attendance records for this period." />;
  return (
    <Table headers={["Date", "In", "Out", "Status", "Hours", "Overtime"]}>
      {rows.map((r) => (
        <tr key={r.id} className={r.isWeekend ? "bg-slate-50" : undefined}>
          <td className={cellClass}>
            {formatDate(r.date)}
            {r.isWeekend && <span className="ml-2 text-xs text-slate-500">weekend</span>}
            {r.isHoliday && <span className="ml-2 text-xs text-amber-700">holiday</span>}
          </td>
          <td className={cellClass}>{formatTime(r.checkIn)}</td>
          <td className={cellClass}>{r.isOpen ? <em className="text-slate-500">open</em> : formatTime(r.checkOut)}</td>
          <td className={cellClass}>
            <StatusBadge status={r.status} />
          </td>
          <td className={cellClass}>{formatHours(r.workingHours)}</td>
          <td className={cellClass}>{formatHours(r.overtimeHours)}</td>
        </tr>
      ))}
    </Table>
  );
}

export function MonthlyView({ employeeId }: { employeeId: string }) {
  const nowDate = new Date();
  const [year, setYear] = useState(nowDate.getUTCFullYear());
  const [month, setMonth] = useState(nowDate.getUTCMonth() + 1);
  const lastDay = new Date(Date.UTC(year, month, 0)).getUTCDate();
  const from = monthStartIso(year, month);
  const to = `${year}-${String(month).padStart(2, "0")}-${String(lastDay).padStart(2, "0")}`;

  const summary = useDepsQuery(() => attendanceApi.monthly(employeeId, year, month), [employeeId, year, month]);
  const days = useDepsQuery(() => attendanceApi.history(employeeId, from, to, 1, 100), [employeeId, from, to]);

  function shift(delta: number) {
    const d = new Date(Date.UTC(year, month - 1 + delta, 1));
    setYear(d.getUTCFullYear());
    setMonth(d.getUTCMonth() + 1);
  }

  const byDate = new Map((days.data?.items ?? []).map((d) => [d.date.slice(0, 10), d]));
  const leading = (new Date(Date.UTC(year, month - 1, 1)).getUTCDay() + 6) % 7;
  const cells: (number | null)[] = [...Array(leading).fill(null), ...Array.from({ length: lastDay }, (_, i) => i + 1)];

  return (
    <div className="space-y-6">
      <Card>
        <div className="mb-4 flex items-center justify-between">
          <Button variant="secondary" onClick={() => shift(-1)} aria-label="Previous month">
            ‹
          </Button>
          <h2 className="text-base font-semibold" aria-live="polite">
            {new Date(Date.UTC(year, month - 1, 1)).toLocaleDateString(undefined, { timeZone: "UTC", month: "long", year: "numeric" })}
          </h2>
          <Button variant="secondary" onClick={() => shift(1)} aria-label="Next month">
            ›
          </Button>
        </div>
        {summary.loading && <Spinner />}
        {summary.error && <ErrorAlert error={summary.error} onRetry={summary.reload} />}
        {summary.data && (
          <dl className="mb-4 grid grid-cols-2 gap-3 text-sm sm:grid-cols-4">
            {[
              ["Days recorded", String(summary.data.daysRecorded)],
              ["Total hours", formatHours(summary.data.totalHours)],
              ["Overtime hours", formatHours(summary.data.overtimeHours)],
              ["Avg hours / day", formatHours(summary.data.averageHoursPerDay)],
              ["Holidays worked", String(summary.data.holidaysWorked ?? 0)],
            ].map(([label, value]) => (
              <div key={label} className="rounded-lg bg-slate-50 p-3">
                <dt className="text-xs text-slate-500">{label}</dt>
                <dd className="text-lg font-semibold text-slate-900">{value}</dd>
              </div>
            ))}
          </dl>
        )}
        <div className="grid grid-cols-7 gap-1 text-center text-xs" role="grid" aria-label="Monthly attendance calendar">
          {["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"].map((d) => (
            <div key={d} role="columnheader" className="py-1 font-medium text-slate-500">
              {d}
            </div>
          ))}
          {cells.map((day, index) => {
            if (day === null) return <div key={`blank-${index}`} role="gridcell" />;
            const key = `${year}-${String(month).padStart(2, "0")}-${String(day).padStart(2, "0")}`;
            const rec = byDate.get(key);
            return (
              <div
                key={key}
                role="gridcell"
                className={`min-h-16 rounded-lg border p-1 text-left ${
                  rec ? "border-indigo-200 bg-indigo-50" : "border-slate-200 bg-white"
                }`}
              >
                <div className="text-slate-500">{day}</div>
                {rec && (
                  <div className="text-slate-800">
                    <div>{formatHours(rec.workingHours)} h</div>
                    {(rec.overtimeHours ?? 0) > 0 && <div className="text-amber-700">+{formatHours(rec.overtimeHours)} OT</div>}
                    {rec.isOpen && <div className="text-emerald-700">open</div>}
                    {rec.isHoliday && <div className="text-amber-700">holiday</div>}
                  </div>
                )}
              </div>
            );
          })}
        </div>
      </Card>
      <Card title="Month detail">
        {days.loading && <Spinner />}
        {days.error && <ErrorAlert error={days.error} onRetry={days.reload} />}
        {days.data && <DayTable rows={[...days.data.items].sort((a, b) => a.date.localeCompare(b.date))} />}
      </Card>
    </div>
  );
}

export function HistoryView({ employeeId }: { employeeId: string }) {
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [page, setPage] = useState(1);
  const pageSize = 15;
  const history = useDepsQuery(() => attendanceApi.history(employeeId, from, to, page, pageSize), [employeeId, from, to, page]);

  return (
    <Card title="History">
      <div className="mb-4 grid gap-4 sm:grid-cols-2">
        <Field label="From" htmlFor="hist-from">
          <input id="hist-from" type="date" className={inputClass} value={from} onChange={(e) => { setFrom(e.target.value); setPage(1); }} />
        </Field>
        <Field label="To" htmlFor="hist-to">
          <input id="hist-to" type="date" className={inputClass} value={to} onChange={(e) => { setTo(e.target.value); setPage(1); }} />
        </Field>
      </div>
      {history.loading && <Spinner />}
      {history.error && <ErrorAlert error={history.error} onRetry={history.reload} />}
      {history.data && (
        <>
          <DayTable rows={history.data.items} />
          <Pager page={history.data.page} pageSize={history.data.pageSize} total={history.data.total} onPage={setPage} />
        </>
      )}
    </Card>
  );
}

function toIsoOrNull(local: string): string | null {
  return local === "" ? null : new Date(local).toISOString();
}

/** Manager correction: pick an employee-day (via the employee id and date), then apply it. */
export function CorrectionForm({ employeeId, onDone }: { employeeId: string; onDone?: () => void }) {
  const toast = useToast();
  const [date, setDate] = useState(todayIso());
  const lookup = useDepsQuery(() => attendanceApi.daily(employeeId, date), [employeeId, date]);
  const [checkIn, setCheckIn] = useState("");
  const [checkOut, setCheckOut] = useState("");
  const [status, setStatus] = useState<AttendanceStatus | "">("");
  const [reason, setReason] = useState("");
  const [errors, setErrors] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);
  const record = lookup.data;

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const problems: string[] = [];
    if (!record) problems.push("There is no attendance record on that date to correct.");
    if (reason.trim() === "") problems.push("A reason is required.");
    if (reason.length > 1000) problems.push("Reason cannot exceed 1000 characters.");
    if (checkIn === "" && checkOut === "" && status === "") problems.push("Change at least one of check-in, check-out or status.");
    if (checkIn !== "" && checkOut !== "" && new Date(checkOut) <= new Date(checkIn)) problems.push("Check-out must be after check-in.");
    setErrors(problems);
    if (problems.length > 0 || !record) return;

    setBusy(true);
    try {
      await attendanceApi.correct(record.id, {
        checkIn: toIsoOrNull(checkIn),
        checkOut: toIsoOrNull(checkOut),
        status: status === "" ? null : status,
        reason: reason.trim(),
      });
      toast.success("Correction applied.");
      setCheckIn("");
      setCheckOut("");
      setStatus("");
      setReason("");
      lookup.reload();
      onDone?.();
    } catch (cause) {
      setErrors([describeError(cause).detail ?? describeError(cause).title]);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Card title="Correct an attendance record">
      <p className="mb-4 text-sm text-slate-600">
        A manager can apply a correction directly; it is recorded in the audit log. Employees should use the correction request
        flow instead, which a manager approves.
      </p>
      <form onSubmit={onSubmit} noValidate className="grid gap-4 sm:grid-cols-2">
        <Field label="Record date" htmlFor="corr-date">
          <input id="corr-date" type="date" className={inputClass} value={date} onChange={(e) => setDate(e.target.value)} />
        </Field>
        <div className="self-end text-sm text-slate-600" aria-live="polite">
          {lookup.loading ? "Looking up record…" : record ? `Current: ${formatTime(record.checkIn)} – ${formatTime(record.checkOut)} (${record.status})` : "No record on this date."}
        </div>
        <Field label="New check-in" htmlFor="corr-in">
          <input id="corr-in" type="datetime-local" className={inputClass} value={checkIn} onChange={(e) => setCheckIn(e.target.value)} />
        </Field>
        <Field label="New check-out" htmlFor="corr-out">
          <input id="corr-out" type="datetime-local" className={inputClass} value={checkOut} onChange={(e) => setCheckOut(e.target.value)} />
        </Field>
        <Field label="Status" htmlFor="corr-status">
          <select id="corr-status" className={inputClass} value={status} onChange={(e) => setStatus(e.target.value as AttendanceStatus | "")}>
            <option value="">Unchanged</option>
            {attendanceStatuses.map((s) => (
              <option key={s} value={s}>
                {s}
              </option>
            ))}
          </select>
        </Field>
        <div className="sm:col-span-2">
          <Field label="Reason (required, max 1000)" htmlFor="corr-reason">
            <textarea id="corr-reason" rows={3} maxLength={1000} className={inputClass} value={reason} onChange={(e) => setReason(e.target.value)} />
          </Field>
        </div>
        <div className="sm:col-span-2">
          <FormErrors errors={errors} />
          <Button type="submit" disabled={busy || !record}>
            {busy ? "Saving…" : "Apply correction"}
          </Button>
        </div>
      </form>
    </Card>
  );
}
