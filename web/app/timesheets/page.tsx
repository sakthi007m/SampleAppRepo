"use client";

import { useCallback, useMemo, useState, type FormEvent } from "react";
import { api, type Project, type Timesheet, type TimesheetEntry, type TimesheetSummary } from "@/lib/api";
import { addDays, fullName, isMonday, useQuery, validateHours } from "@/lib/hooks";
import { useToast } from "@/components/toast";
import { Button, Card, EmptyState, ErrorAlert, Field, PageHeader, Spinner, StatusBadge, cellClass, inputClass } from "@/components/ui";

const DAY_LABELS = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];
const NOTES_MAX = 1000;
const hoursFormat = (n: number) => n.toFixed(2);

export default function TimesheetsPage() {
  const toast = useToast();
  const employees = useQuery(api.listEmployees);
  const projects = useQuery(api.listProjects);

  const [employeeId, setEmployeeId] = useState("");
  const [weekStart, setWeekStart] = useState("");
  const [pickError, setPickError] = useState<{ employee?: string; week?: string }>({});
  const [loadingSheet, setLoadingSheet] = useState(false);
  const [sheet, setSheet] = useState<Timesheet | null>(null);
  const [summary, setSummary] = useState<TimesheetSummary | null>(null);

  const refresh = useCallback(async (id: string) => {
    const [freshSheet, freshSummary] = await Promise.all([api.getTimesheet(id), api.getTimesheetSummary(id)]);
    setSheet(freshSheet);
    setSummary(freshSummary);
  }, []);

  async function onLoad(event: FormEvent) {
    event.preventDefault();
    const next: typeof pickError = {};
    if (employeeId === "") next.employee = "Select an employee.";
    if (weekStart === "") next.week = "Pick the Monday that starts the week.";
    else if (!isMonday(weekStart)) next.week = `${weekStart} is not a Monday. Pick the Monday that starts the week.`;
    setPickError(next);
    if (Object.keys(next).length > 0) return;

    setLoadingSheet(true);
    try {
      const draft = await api.getOrCreateDraft(employeeId, weekStart);
      await refresh(draft.id);
    } catch (cause) {
      setSheet(null);
      setSummary(null);
      toast.error(cause);
    } finally {
      setLoadingSheet(false);
    }
  }

  const employee = employees.data?.find((e) => e.id === sheet?.employeeId);

  return (
    <>
      <PageHeader title="Timesheets" subtitle="Open or create a weekly timesheet, record hours, then submit it for review." />
      <Card className="mb-6">
        <form onSubmit={onLoad} noValidate className="grid gap-4 sm:grid-cols-[1fr_1fr_auto] sm:items-start">
          <Field label="Employee" htmlFor="ts-employee" error={pickError.employee}>
            <select id="ts-employee" className={inputClass} value={employeeId} onChange={(e) => setEmployeeId(e.target.value)}>
              <option value="">Select an employee…</option>
              {employees.data?.map((e) => (
                <option key={e.id} value={e.id}>
                  {fullName(e)} ({e.code})
                </option>
              ))}
            </select>
          </Field>
          <Field label="Week starting (Monday)" htmlFor="ts-week" error={pickError.week}>
            <input id="ts-week" type="date" className={inputClass} value={weekStart} onChange={(e) => setWeekStart(e.target.value)} />
          </Field>
          <div className="sm:pt-6">
            <Button type="submit" disabled={loadingSheet}>
              {loadingSheet ? "Loading…" : "Open timesheet"}
            </Button>
          </div>
        </form>
        {employees.error && <div className="mt-4"><ErrorAlert error={employees.error} onRetry={employees.reload} /></div>}
      </Card>

      {loadingSheet && <Spinner label="Opening timesheet…" />}
      {sheet && summary && (
        <SheetView
          key={sheet.id}
          sheet={sheet}
          summary={summary}
          employeeName={fullName(employee)}
          projects={projects.data ?? []}
          projectsError={projects.error}
          employees={employees.data ?? []}
          onChanged={() => refresh(sheet.id)}
        />
      )}
    </>
  );
}

interface SheetViewProps {
  sheet: Timesheet;
  summary: TimesheetSummary;
  employeeName: string;
  projects: Project[];
  projectsError: { title: string; detail: string | null } | null;
  employees: { id: string; firstName: string | null; lastName: string | null; code: string | null; status: string }[];
  onChanged: () => Promise<void>;
}

function SheetView({ sheet, summary, employeeName, projects, projectsError, employees, onChanged }: SheetViewProps) {
  const toast = useToast();
  const editable = sheet.status === "Draft" || sheet.status === "Rejected";
  const entries = useMemo(() => sheet.entries ?? [], [sheet.entries]);
  const days = useMemo(() => DAY_LABELS.map((label, i) => ({ label, date: addDays(sheet.weekStartDate, i) })), [sheet.weekStartDate]);
  const weekEnd = days[6].date;

  const projectName = (id: string) => {
    const p = projects.find((x) => x.id === id);
    return p ? `${p.code} — ${p.name}` : id.slice(0, 8);
  };
  const personName = (id: string | null) => {
    const e = employees.find((x) => x.id === id);
    return e ? fullName(e) : "—";
  };

  // Exclude finished projects and those that begin after the week ends; the API still checks assignments.
  const selectableProjects = projects.filter((p) => (p.status === "Active" || p.status === "Planned") && p.startDate <= weekEnd);

  const projectIdsInGrid = Array.from(new Set(entries.map((e) => e.projectId)));
  const hoursAt = (projectId: string, date: string) =>
    entries.filter((e) => e.projectId === projectId && e.workDate === date).reduce((sum, e) => sum + e.hours, 0);
  const dayTotal = (date: string) => entries.filter((e) => e.workDate === date).reduce((sum, e) => sum + e.hours, 0);

  const [entryForm, setEntryForm] = useState({ projectId: "", workDate: days[0].date, hours: "", notes: "" });
  const [entryErrors, setEntryErrors] = useState<Record<string, string>>({});
  const [busy, setBusy] = useState(false);

  async function run(action: () => Promise<unknown>, successMessage: string): Promise<boolean> {
    setBusy(true);
    try {
      await action();
      await onChanged();
      toast.success(successMessage);
      return true;
    } catch (cause) {
      toast.error(cause);
      return false;
    } finally {
      setBusy(false);
    }
  }

  async function onSaveEntry(event: FormEvent) {
    event.preventDefault();
    const next: Record<string, string> = {};
    if (entryForm.projectId === "") next.projectId = "Select a project.";
    if (entryForm.workDate < days[0].date || entryForm.workDate > weekEnd) next.workDate = `Date must be between ${days[0].date} and ${weekEnd}.`;
    const hoursError = validateHours(entryForm.hours);
    if (hoursError) next.hours = hoursError;
    if (entryForm.notes.length > NOTES_MAX) next.notes = `Notes must be ${NOTES_MAX} characters or fewer.`;
    setEntryErrors(next);
    if (Object.keys(next).length > 0) return;

    const saved = await run(
      () =>
        api.saveEntry(sheet.id, {
          projectId: entryForm.projectId,
          workDate: entryForm.workDate,
          hours: Number(entryForm.hours),
          notes: entryForm.notes.trim() || null,
        }),
      "Entry saved.",
    );
    if (saved) setEntryForm((f) => ({ ...f, hours: "", notes: "" }));
  }

  function editEntry(entry: TimesheetEntry) {
    setEntryForm({ projectId: entry.projectId, workDate: entry.workDate, hours: hoursFormat(entry.hours), notes: entry.notes ?? "" });
    setEntryErrors({});
    document.getElementById("entry-hours")?.focus();
  }

  return (
    <div className="space-y-6">
      <Card>
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div>
            <h2 className="text-lg font-semibold">
              {employeeName} <span className="font-normal text-slate-500">· week of {sheet.weekStartDate}</span>
            </h2>
            <p className="mt-1 text-sm text-slate-600">Total this week: {hoursFormat(summary.totalHours)} h</p>
          </div>
          <StatusBadge status={sheet.status} />
        </div>
        {sheet.status === "Rejected" && sheet.rejectionReason && (
          <div role="alert" className="mt-4 rounded-lg border border-red-200 bg-red-50 p-3 text-sm text-red-900">
            <p className="font-semibold">Rejected by {personName(sheet.rejectedById)}</p>
            <p className="mt-1 whitespace-pre-wrap">{sheet.rejectionReason}</p>
            <p className="mt-1 text-xs">Update the entries and submit again.</p>
          </div>
        )}
        {sheet.status === "Approved" && <p className="mt-4 text-sm text-emerald-800">Approved by {personName(sheet.approvedById)}.</p>}
        {sheet.status === "Submitted" && <p className="mt-4 text-sm text-blue-800">Awaiting review. Entries are locked.</p>}
      </Card>

      <Card title="Weekly grid">
        <div className="overflow-x-auto">
          <table className="w-full min-w-[40rem] text-left text-sm">
            <thead className="border-b border-slate-200 text-xs text-slate-500 uppercase">
              <tr>
                <th scope="col" className="px-3 py-2">Project</th>
                {days.map((d) => (
                  <th key={d.date} scope="col" className="px-3 py-2 text-right">
                    {d.label}
                    <span className="block font-normal normal-case">{d.date.slice(5)}</span>
                  </th>
                ))}
                <th scope="col" className="px-3 py-2 text-right">Total</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {projectIdsInGrid.length === 0 && (
                <tr>
                  <td colSpan={9} className="p-4">
                    <EmptyState message="No entries yet. Add hours below." />
                  </td>
                </tr>
              )}
              {projectIdsInGrid.map((pid) => (
                <tr key={pid}>
                  <th scope="row" className={`${cellClass} font-medium`}>{projectName(pid)}</th>
                  {days.map((d) => {
                    const h = hoursAt(pid, d.date);
                    return (
                      <td key={d.date} className={`${cellClass} text-right tabular-nums`}>
                        {h > 0 ? hoursFormat(h) : "·"}
                      </td>
                    );
                  })}
                  <td className={`${cellClass} text-right font-medium tabular-nums`}>
                    {hoursFormat(summary.hoursByProject?.find((x) => x.projectId === pid)?.hours ?? 0)}
                  </td>
                </tr>
              ))}
            </tbody>
            <tfoot className="border-t-2 border-slate-200 font-semibold">
              <tr>
                <th scope="row" className={cellClass}>Daily total</th>
                {days.map((d) => (
                  <td key={d.date} className={`${cellClass} text-right tabular-nums`}>
                    {hoursFormat(dayTotal(d.date))}
                  </td>
                ))}
                <td className={`${cellClass} text-right tabular-nums`}>{hoursFormat(summary.totalHours)}</td>
              </tr>
            </tfoot>
          </table>
        </div>
      </Card>

      <div className="grid gap-6 xl:grid-cols-2">
        <Card title="Entries">
          {entries.length === 0 ? (
            <EmptyState message="Nothing recorded for this week." />
          ) : (
            <ul className="divide-y divide-slate-100">
              {[...entries]
                .sort((a, b) => a.workDate.localeCompare(b.workDate))
                .map((entry) => (
                  <li key={entry.id} className="flex items-start justify-between gap-3 py-3 text-sm">
                    <div className="min-w-0">
                      <p className="font-medium">
                        {entry.workDate} · {hoursFormat(entry.hours)} h
                      </p>
                      <p className="truncate text-slate-600">{projectName(entry.projectId)}</p>
                      {entry.notes && <p className="mt-1 break-words text-slate-500">{entry.notes}</p>}
                    </div>
                    <div className="flex shrink-0 gap-2">
                      <Button variant="secondary" disabled={!editable || busy} onClick={() => editEntry(entry)} aria-label={`Edit entry for ${entry.workDate}`}>
                        Edit
                      </Button>
                      <Button variant="danger" disabled={!editable || busy} onClick={() => run(() => api.deleteEntry(sheet.id, entry.id), "Entry removed.")} aria-label={`Remove entry for ${entry.workDate}`}>
                        Remove
                      </Button>
                    </div>
                  </li>
                ))}
            </ul>
          )}
        </Card>

        <Card title="Add or update entry">
          {!editable && <p className="mb-3 text-sm text-slate-600">Entries cannot be changed while the timesheet is {sheet.status}.</p>}
          {projectsError && <ErrorAlert error={projectsError} />}
          <form onSubmit={onSaveEntry} noValidate className="space-y-4">
            <fieldset disabled={!editable || busy} className="space-y-4">
              <Field label="Project" htmlFor="entry-project" error={entryErrors.projectId} hint="Only active or planned projects the employee is assigned to will be accepted.">
                <select id="entry-project" className={inputClass} value={entryForm.projectId} onChange={(e) => setEntryForm((f) => ({ ...f, projectId: e.target.value }))}>
                  <option value="">Select a project…</option>
                  {selectableProjects.map((p) => (
                    <option key={p.id} value={p.id}>
                      {p.code} — {p.name}
                    </option>
                  ))}
                </select>
              </Field>
              <Field label="Date" htmlFor="entry-date" error={entryErrors.workDate}>
                <select id="entry-date" className={inputClass} value={entryForm.workDate} onChange={(e) => setEntryForm((f) => ({ ...f, workDate: e.target.value }))}>
                  {days.map((d) => (
                    <option key={d.date} value={d.date}>
                      {d.label} {d.date}
                    </option>
                  ))}
                </select>
              </Field>
              <Field label="Hours" htmlFor="entry-hours" error={entryErrors.hours} hint="Greater than 0, up to 24, at most 2 decimals. Saving an existing project and date updates it.">
                <input id="entry-hours" inputMode="decimal" className={inputClass} value={entryForm.hours} onChange={(e) => setEntryForm((f) => ({ ...f, hours: e.target.value }))} aria-invalid={!!entryErrors.hours} />
              </Field>
              <Field label="Notes (optional)" htmlFor="entry-notes" error={entryErrors.notes} hint={`${entryForm.notes.length}/${NOTES_MAX}`}>
                <textarea id="entry-notes" rows={3} className={inputClass} value={entryForm.notes} onChange={(e) => setEntryForm((f) => ({ ...f, notes: e.target.value }))} />
              </Field>
              <Button type="submit">Save entry</Button>
            </fieldset>
          </form>
        </Card>
      </div>

      <Card title="Submit">
        <p className="mb-3 text-sm text-slate-600">Submitting locks the timesheet for review. At least one entry is required.</p>
        <Button disabled={!editable || busy || entries.length === 0} onClick={() => run(() => api.submitTimesheet(sheet.id), "Timesheet submitted.")}>
          Submit timesheet
        </Button>
      </Card>

      <ReviewPanel sheet={sheet} employees={employees} busy={busy} run={run} />
    </div>
  );
}

function ReviewPanel({
  sheet,
  employees,
  busy,
  run,
}: {
  sheet: Timesheet;
  employees: SheetViewProps["employees"];
  busy: boolean;
  run: (action: () => Promise<unknown>, message: string) => Promise<boolean>;
}) {
  const [approverId, setApproverId] = useState("");
  const [reason, setReason] = useState("");
  const [errors, setErrors] = useState<{ approver?: string; reason?: string }>({});
  const reviewable = sheet.status === "Submitted";
  const approvers = employees.filter((e) => e.id !== sheet.employeeId && e.status === "Active");

  async function approve() {
    if (approverId === "") return setErrors({ approver: "Select an approver." });
    setErrors({});
    await run(() => api.approveTimesheet(sheet.id, approverId), "Timesheet approved.");
  }

  async function reject() {
    const next: typeof errors = {};
    if (approverId === "") next.approver = "Select an approver.";
    if (reason.trim() === "") next.reason = "A rejection reason is required.";
    else if (reason.length > NOTES_MAX) next.reason = `Reason must be ${NOTES_MAX} characters or fewer.`;
    setErrors(next);
    if (Object.keys(next).length > 0) return;
    if (await run(() => api.rejectTimesheet(sheet.id, approverId, reason.trim()), "Timesheet rejected.")) setReason("");
  }

  return (
    <Card title="Review">
      {!reviewable && <p className="mb-3 text-sm text-slate-600">Only submitted timesheets can be approved or rejected (currently {sheet.status}).</p>}
      <div className="grid gap-4 md:grid-cols-2">
        <Field label="Approver" htmlFor="review-approver" error={errors.approver} hint="The employee cannot review their own timesheet.">
          <select id="review-approver" className={inputClass} value={approverId} disabled={!reviewable || busy} onChange={(e) => setApproverId(e.target.value)}>
            <option value="">Select an approver…</option>
            {approvers.map((e) => (
              <option key={e.id} value={e.id}>
                {fullName(e)} ({e.code})
              </option>
            ))}
          </select>
        </Field>
        <Field label="Rejection reason" htmlFor="review-reason" error={errors.reason} hint={`Required to reject. ${reason.length}/${NOTES_MAX}`}>
          <textarea id="review-reason" rows={3} className={inputClass} value={reason} disabled={!reviewable || busy} onChange={(e) => setReason(e.target.value)} />
        </Field>
      </div>
      <div className="mt-4 flex gap-3">
        <Button disabled={!reviewable || busy} onClick={approve}>
          Approve
        </Button>
        <Button variant="danger" disabled={!reviewable || busy} onClick={reject}>
          Reject
        </Button>
      </div>
    </Card>
  );
}
