"use client";

import { useState, type FormEvent } from "react";
import { api, describeError } from "@/lib/api";
import { fullName, useQuery } from "@/lib/hooks";
import { useToast } from "@/components/toast";
import { Button, Card, EmptyState, ErrorAlert, Field, Spinner, StatusBadge, Table, cellClass, inputClass } from "@/components/ui";
import { formatDate, formatDateTime, humanize } from "@/lib/modules/format";
import {
  pipelineStages,
  recruitmentApi,
  stageTransitions,
  type ApplicationStage,
  type Candidate,
  type JobApplication,
  type JobOpening,
} from "@/lib/modules/recruitment";
import { useDepsQuery } from "@/lib/modules/use-module-query";
import { Dialog, FormErrors, Pager, type EmployeeContext } from "./shared";

const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

export function OpeningsTab() {
  const toast = useToast();
  const departments = useQuery(api.listDepartments);
  const designations = useQuery(api.listDesignations);
  const [status, setStatus] = useState("");
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(1);
  const [creating, setCreating] = useState(false);
  const q = useDepsQuery(() => recruitmentApi.openings(status, search, page, 20), [status, search, page]);

  async function run(action: () => Promise<unknown>, done: string) {
    try {
      await action();
      toast.success(done);
      q.reload();
    } catch (cause) {
      toast.error(cause);
    }
  }

  const deptName = (id: string) => departments.data?.find((d) => d.id === id)?.name ?? id.slice(0, 8);

  return (
    <Card title="Job openings">
      <div className="mb-4 flex flex-wrap items-end gap-3">
        <div className="w-40">
          <Field label="Status" htmlFor="op-status">
            <select id="op-status" className={inputClass} value={status} onChange={(e) => { setStatus(e.target.value); setPage(1); }}>
              <option value="">All</option>
              {["Draft", "Open", "Closed"].map((s) => (
                <option key={s}>{s}</option>
              ))}
            </select>
          </Field>
        </div>
        <div className="w-56">
          <Field label="Search" htmlFor="op-search">
            <input id="op-search" type="search" className={inputClass} value={search} onChange={(e) => { setSearch(e.target.value); setPage(1); }} />
          </Field>
        </div>
        <Button className="ml-auto" onClick={() => setCreating(true)}>New opening</Button>
      </div>
      {q.loading && !q.data && <Spinner />}
      {q.error && <ErrorAlert error={q.error} onRetry={q.reload} />}
      {q.data &&
        (q.data.items.length === 0 ? (
          <EmptyState message="No job openings yet." />
        ) : (
          <>
            <Table headers={["Title", "Department", "Positions", "Opened", "Status", "Actions"]}>
              {q.data.items.map((o: JobOpening) => (
                <tr key={o.id}>
                  <td className={cellClass}>{o.title}</td>
                  <td className={cellClass}>{deptName(o.departmentId)}</td>
                  <td className={cellClass}>{o.positions}</td>
                  <td className={cellClass}>{formatDate(o.openedOn)}</td>
                  <td className={cellClass}><StatusBadge status={o.status} /></td>
                  <td className={cellClass}>
                    {o.status === "Draft" && <Button variant="secondary" onClick={() => run(() => recruitmentApi.openOpening(o.id), "Opening published.")}>Open</Button>}
                    {o.status === "Open" && <Button variant="secondary" onClick={() => run(() => recruitmentApi.closeOpening(o.id), "Opening closed.")}>Close</Button>}
                  </td>
                </tr>
              ))}
            </Table>
            <Pager page={q.data.page} pageSize={q.data.pageSize} total={q.data.total} onPage={setPage} />
          </>
        ))}
      {creating && (
        <OpeningForm
          departments={departments.data ?? []}
          designations={designations.data ?? []}
          onClose={() => setCreating(false)}
          onSaved={q.reload}
        />
      )}
    </Card>
  );
}

function OpeningForm({
  departments,
  designations,
  onClose,
  onSaved,
}: {
  departments: { id: string; name: string | null }[];
  designations: { id: string; title: string | null }[];
  onClose: () => void;
  onSaved: () => void;
}) {
  const toast = useToast();
  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [departmentId, setDepartmentId] = useState("");
  const [designationId, setDesignationId] = useState("");
  const [positions, setPositions] = useState("1");
  const [errors, setErrors] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const problems: string[] = [];
    const count = Number(positions);
    if (title.trim() === "" || title.length > 200) problems.push("Title is required (max 200 characters).");
    if (description.length > 8000) problems.push("Description cannot exceed 8000 characters.");
    if (departmentId === "") problems.push("Choose a department.");
    if (!Number.isInteger(count) || count < 1 || count > 10000) problems.push("Positions must be a whole number from 1 to 10000.");
    setErrors(problems);
    if (problems.length > 0) return;
    setBusy(true);
    try {
      await recruitmentApi.createOpening({ title: title.trim(), description: description.trim() || null, departmentId, designationId: designationId || null, positions: count });
      toast.success("Draft opening created.");
      onSaved();
      onClose();
    } catch (cause) {
      const d = describeError(cause);
      setErrors([d.detail ?? d.title]);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog open title="New job opening" onClose={onClose}>
      <form onSubmit={onSubmit} noValidate className="space-y-3">
        <Field label="Title" htmlFor="jo-title">
          <input id="jo-title" maxLength={200} className={inputClass} value={title} onChange={(e) => setTitle(e.target.value)} />
        </Field>
        <Field label="Description" htmlFor="jo-desc">
          <textarea id="jo-desc" rows={3} maxLength={8000} className={inputClass} value={description} onChange={(e) => setDescription(e.target.value)} />
        </Field>
        <div className="grid gap-3 sm:grid-cols-2">
          <Field label="Department" htmlFor="jo-dept">
            <select id="jo-dept" className={inputClass} value={departmentId} onChange={(e) => setDepartmentId(e.target.value)}>
              <option value="">Select…</option>
              {departments.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
            </select>
          </Field>
          <Field label="Designation" htmlFor="jo-desig">
            <select id="jo-desig" className={inputClass} value={designationId} onChange={(e) => setDesignationId(e.target.value)}>
              <option value="">None</option>
              {designations.map((d) => <option key={d.id} value={d.id}>{d.title}</option>)}
            </select>
          </Field>
          <Field label="Positions" htmlFor="jo-pos">
            <input id="jo-pos" inputMode="numeric" className={inputClass} value={positions} onChange={(e) => setPositions(e.target.value)} />
          </Field>
        </div>
        <FormErrors errors={errors} />
        <div className="flex justify-end gap-2">
          <Button variant="secondary" onClick={onClose}>Cancel</Button>
          <Button type="submit" disabled={busy}>{busy ? "Saving…" : "Create opening"}</Button>
        </div>
      </form>
    </Dialog>
  );
}

export function CandidatesTab() {
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(1);
  const [creating, setCreating] = useState(false);
  const q = useDepsQuery(() => recruitmentApi.candidates(search, page, 20), [search, page]);

  return (
    <Card title="Candidates">
      <div className="mb-4 flex flex-wrap items-end gap-3">
        <div className="w-64">
          <Field label="Search name or email" htmlFor="cand-search">
            <input id="cand-search" type="search" className={inputClass} value={search} onChange={(e) => { setSearch(e.target.value); setPage(1); }} />
          </Field>
        </div>
        <Button className="ml-auto" onClick={() => setCreating(true)}>New candidate</Button>
      </div>
      {q.loading && !q.data && <Spinner />}
      {q.error && <ErrorAlert error={q.error} onRetry={q.reload} />}
      {q.data &&
        (q.data.items.length === 0 ? (
          <EmptyState message="No candidates found." />
        ) : (
          <>
            <Table headers={["Name", "Email", "Phone", "Resume"]}>
              {q.data.items.map((c: Candidate) => (
                <tr key={c.id}>
                  <td className={cellClass}>{c.firstName} {c.lastName}</td>
                  <td className={cellClass}>{c.email}</td>
                  <td className={cellClass}>{c.phone ?? "—"}</td>
                  <td className={cellClass}>
                    {c.resumeUrl && /^https?:\/\//i.test(c.resumeUrl) ? (
                      <a href={c.resumeUrl} target="_blank" rel="noopener noreferrer" className="text-indigo-700 hover:underline">View</a>
                    ) : (
                      c.resumeUrl ?? "—"
                    )}
                  </td>
                </tr>
              ))}
            </Table>
            <Pager page={q.data.page} pageSize={q.data.pageSize} total={q.data.total} onPage={setPage} />
          </>
        ))}
      {creating && <CandidateForm onClose={() => setCreating(false)} onSaved={q.reload} />}
    </Card>
  );
}

function CandidateForm({ onClose, onSaved }: { onClose: () => void; onSaved: () => void }) {
  const toast = useToast();
  const [firstName, setFirstName] = useState("");
  const [lastName, setLastName] = useState("");
  const [email, setEmail] = useState("");
  const [phone, setPhone] = useState("");
  const [resume, setResume] = useState("");
  const [errors, setErrors] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const problems: string[] = [];
    if (firstName.trim() === "" || firstName.length > 100) problems.push("First name is required (max 100 characters).");
    if (lastName.trim() === "" || lastName.length > 100) problems.push("Last name is required (max 100 characters).");
    if (!EMAIL_PATTERN.test(email.trim()) || email.length > 320) problems.push("A valid email address is required.");
    if (phone.length > 30) problems.push("Phone cannot exceed 30 characters.");
    if (resume.length > 2000) problems.push("Resume URL cannot exceed 2000 characters.");
    setErrors(problems);
    if (problems.length > 0) return;
    setBusy(true);
    try {
      await recruitmentApi.createCandidate({ firstName: firstName.trim(), lastName: lastName.trim(), email: email.trim(), phone: phone.trim() || null, resumeUrl: resume.trim() || null });
      toast.success("Candidate created.");
      onSaved();
      onClose();
    } catch (cause) {
      const d = describeError(cause);
      setErrors([d.detail ?? d.title]);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog open title="New candidate" onClose={onClose}>
      <form onSubmit={onSubmit} noValidate className="grid gap-3 sm:grid-cols-2">
        <Field label="First name" htmlFor="cd-first"><input id="cd-first" className={inputClass} value={firstName} onChange={(e) => setFirstName(e.target.value)} /></Field>
        <Field label="Last name" htmlFor="cd-last"><input id="cd-last" className={inputClass} value={lastName} onChange={(e) => setLastName(e.target.value)} /></Field>
        <div className="sm:col-span-2"><Field label="Email" htmlFor="cd-email"><input id="cd-email" type="email" className={inputClass} value={email} onChange={(e) => setEmail(e.target.value)} /></Field></div>
        <Field label="Phone" htmlFor="cd-phone"><input id="cd-phone" className={inputClass} value={phone} onChange={(e) => setPhone(e.target.value)} /></Field>
        <Field label="Resume URL" htmlFor="cd-resume"><input id="cd-resume" className={inputClass} value={resume} onChange={(e) => setResume(e.target.value)} /></Field>
        <div className="sm:col-span-2"><FormErrors errors={errors} /></div>
        <div className="flex justify-end gap-2 sm:col-span-2">
          <Button variant="secondary" onClick={onClose}>Cancel</Button>
          <Button type="submit" disabled={busy}>{busy ? "Saving…" : "Create candidate"}</Button>
        </div>
      </form>
    </Dialog>
  );
}

function ScheduleDialog({ app, ctx, onClose, onSaved }: { app: JobApplication; ctx: EmployeeContext; onClose: () => void; onSaved: () => void }) {
  const toast = useToast();
  const [interviewerId, setInterviewerId] = useState("");
  const [when, setWhen] = useState("");
  const [duration, setDuration] = useState("60");
  const [errors, setErrors] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const problems: string[] = [];
    if (interviewerId === "") problems.push("Choose an interviewer.");
    if (when === "") problems.push("Choose a date and time.");
    else if (new Date(when).getTime() <= Date.now()) problems.push("The interview must be scheduled in the future.");
    const minutes = Number(duration);
    if (!Number.isInteger(minutes) || minutes < 5 || minutes > 480) problems.push("Duration must be a whole number of minutes from 5 to 480.");
    setErrors(problems);
    if (problems.length > 0) return;
    setBusy(true);
    try {
      await recruitmentApi.schedule(app.id, interviewerId, new Date(when).toISOString(), Number(duration));
      toast.success("Interview scheduled.");
      onSaved();
      onClose();
    } catch (cause) {
      const d = describeError(cause);
      setErrors([d.detail ?? d.title]);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog open title={`Schedule interview – ${app.candidateName}`} onClose={onClose}>
      <form onSubmit={onSubmit} noValidate className="space-y-3">
        <Field label="Interviewer" htmlFor="iv-who">
          <select id="iv-who" className={inputClass} value={interviewerId} onChange={(e) => setInterviewerId(e.target.value)}>
            <option value="">Select…</option>
            {ctx.employees.map((e) => <option key={e.id} value={e.id}>{fullName(e)}</option>)}
          </select>
        </Field>
        <Field label="Date and time" htmlFor="iv-when" hint="The interviewer must be active and free for the whole duration.">
          <input id="iv-when" type="datetime-local" className={inputClass} value={when} onChange={(e) => setWhen(e.target.value)} />
        </Field>
        <Field label="Duration (minutes)" htmlFor="iv-dur">
          <input id="iv-dur" inputMode="numeric" className={inputClass} value={duration} onChange={(e) => setDuration(e.target.value)} />
        </Field>
        <FormErrors errors={errors} />
        <div className="flex justify-end gap-2">
          <Button variant="secondary" onClick={onClose}>Cancel</Button>
          <Button type="submit" disabled={busy}>{busy ? "Scheduling…" : "Schedule"}</Button>
        </div>
      </form>
    </Dialog>
  );
}

function AcceptOfferDialog({ app, ctx, onClose, onSaved }: { app: JobApplication; ctx: EmployeeContext; onClose: () => void; onSaved: () => void }) {
  const toast = useToast();
  const designations = useQuery(api.listDesignations);
  const [designationId, setDesignationId] = useState("");
  const [managerId, setManagerId] = useState("");
  const [hireDate, setHireDate] = useState("");
  const [code, setCode] = useState("");
  const [errors, setErrors] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);

  async function confirm() {
    const problems: string[] = [];
    if (code.length > 30) problems.push("Employee code cannot exceed 30 characters.");
    setErrors(problems);
    if (problems.length > 0) return;
    setBusy(true);
    try {
      const result = await recruitmentApi.acceptOffer(app.id, {
        designationId: designationId || null,
        managerId: managerId || null,
        hireDate: hireDate || null,
        employeeCode: code.trim() || null,
      });
      toast.success(
        result.created
          ? `${result.employee.firstName} ${result.employee.lastName} is now employee ${result.employee.code}.`
          : `Already converted: employee ${result.employee.code}.`,
      );
      onSaved();
      onClose();
    } catch (cause) {
      const d = describeError(cause);
      setErrors([d.detail ?? d.title]);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog open title="Accept offer and convert to employee" onClose={onClose}>
      <p className="mb-4 text-sm text-slate-700">
        This marks <strong>{app.candidateName}</strong>’s application as Hired and creates an active employee record for{" "}
        <strong>{app.candidateEmail}</strong>. This cannot be undone from this screen.
      </p>
      <div className="grid gap-3 sm:grid-cols-2">
        <Field label="Designation" htmlFor="ao-desig">
          <select id="ao-desig" className={inputClass} value={designationId} onChange={(e) => setDesignationId(e.target.value)}>
            <option value="">Use job opening default</option>
            {designations.data?.map((d) => <option key={d.id} value={d.id}>{d.title}</option>)}
          </select>
        </Field>
        <Field label="Manager" htmlFor="ao-mgr">
          <select id="ao-mgr" className={inputClass} value={managerId} onChange={(e) => setManagerId(e.target.value)}>
            <option value="">None</option>
            {ctx.employees.map((e) => <option key={e.id} value={e.id}>{fullName(e)}</option>)}
          </select>
        </Field>
        <Field label="Hire date" htmlFor="ao-date" hint="Defaults to today.">
          <input id="ao-date" type="date" className={inputClass} value={hireDate} onChange={(e) => setHireDate(e.target.value)} />
        </Field>
        <Field label="Employee code" htmlFor="ao-code" hint="Generated when empty.">
          <input id="ao-code" maxLength={30} className={inputClass} value={code} onChange={(e) => setCode(e.target.value)} />
        </Field>
      </div>
      <div className="mt-3"><FormErrors errors={errors} /></div>
      <div className="mt-4 flex justify-end gap-2">
        <Button variant="secondary" onClick={onClose}>Cancel</Button>
        <Button disabled={busy} onClick={confirm}>{busy ? "Converting…" : "Confirm and convert"}</Button>
      </div>
    </Dialog>
  );
}

export function PipelineTab({ ctx }: { ctx: EmployeeContext }) {
  const toast = useToast();
  const openingList = useDepsQuery(() => recruitmentApi.openings("", "", 1, 100), []);
  const [openingId, setOpeningId] = useState("");
  const [applyCandidate, setApplyCandidate] = useState("");
  const [scheduling, setScheduling] = useState<JobApplication | null>(null);
  const [accepting, setAccepting] = useState<JobApplication | null>(null);
  const apps = useDepsQuery(() => recruitmentApi.applications(openingId, 1, 100), [openingId]);
  const candidates = useDepsQuery(() => recruitmentApi.candidates("", 1, 100), []);

  async function run(action: () => Promise<unknown>, done: string) {
    try {
      await action();
      toast.success(done);
      apps.reload();
    } catch (cause) {
      toast.error(cause);
    }
  }

  const items = apps.data?.items ?? [];
  const selectedOpening = openingList.data?.items.find((o) => o.id === openingId);

  return (
    <>
      <Card className="mb-5">
        <div className="flex flex-wrap items-end gap-3">
          <div className="w-64">
            <Field label="Job opening" htmlFor="pl-opening">
              <select id="pl-opening" className={inputClass} value={openingId} onChange={(e) => setOpeningId(e.target.value)}>
                <option value="">All openings</option>
                {openingList.data?.items.map((o) => <option key={o.id} value={o.id}>{o.title} ({o.status})</option>)}
              </select>
            </Field>
          </div>
          {selectedOpening && selectedOpening.status === "Open" && (
            <>
              <div className="w-64">
                <Field label="Add candidate to this opening" htmlFor="pl-cand">
                  <select id="pl-cand" className={inputClass} value={applyCandidate} onChange={(e) => setApplyCandidate(e.target.value)}>
                    <option value="">Select a candidate…</option>
                    {candidates.data?.items.map((c) => <option key={c.id} value={c.id}>{c.firstName} {c.lastName}</option>)}
                  </select>
                </Field>
              </div>
              <Button
                disabled={applyCandidate === ""}
                onClick={() => run(() => recruitmentApi.apply(selectedOpening.id, applyCandidate), "Application created.")}
              >
                Create application
              </Button>
            </>
          )}
        </div>
      </Card>
      {apps.loading && !apps.data && <Spinner />}
      {apps.error && <ErrorAlert error={apps.error} onRetry={apps.reload} />}
      {apps.data && (
        <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
          {pipelineStages.map((stage) => {
            const column = items.filter((a) => a.status === stage);
            return (
              <section key={stage} aria-label={`${stage} applications`} className="rounded-xl border border-slate-200 bg-slate-100/60 p-3">
                <h3 className="mb-3 flex items-center justify-between text-sm font-semibold text-slate-800">
                  {stage}
                  <span className="rounded-full bg-white px-2 text-xs text-slate-600">{column.length}</span>
                </h3>
                <ul className="space-y-2">
                  {column.map((a) => (
                    <li key={a.id} className="rounded-lg border border-slate-200 bg-white p-3 text-sm shadow-sm">
                      <p className="font-medium text-slate-900">{a.candidateName}</p>
                      <p className="text-xs text-slate-500">{a.jobTitle} · applied {formatDate(a.appliedAt)}</p>
                      <div className="mt-2 flex flex-wrap gap-2">
                        {stageTransitions[a.status].map((next: ApplicationStage) => (
                          <Button
                            key={next}
                            variant={next === "Rejected" || next === "Withdrawn" ? "danger" : "secondary"}
                            className="px-2 py-1 text-xs"
                            onClick={() =>
                              next === "Withdrawn"
                                ? run(() => recruitmentApi.withdraw(a.id), "Application withdrawn.")
                                : run(() => recruitmentApi.advance(a.id, next), `Moved to ${next}.`)
                            }
                          >
                            {next === "Rejected" ? "Reject" : next === "Withdrawn" ? "Withdraw" : `→ ${next}`}
                          </Button>
                        ))}
                        {(a.status === "Screening" || a.status === "Interviewing") && (
                          <Button variant="secondary" className="px-2 py-1 text-xs" onClick={() => setScheduling(a)}>Schedule interview</Button>
                        )}
                        {a.status === "Offered" && (
                          <Button className="px-2 py-1 text-xs" onClick={() => setAccepting(a)}>Accept offer</Button>
                        )}
                      </div>
                    </li>
                  ))}
                  {column.length === 0 && <li className="py-3 text-center text-xs text-slate-400">No applications</li>}
                </ul>
              </section>
            );
          })}
        </div>
      )}
      {scheduling && <ScheduleDialog app={scheduling} ctx={ctx} onClose={() => setScheduling(null)} onSaved={apps.reload} />}
      {accepting && <AcceptOfferDialog app={accepting} ctx={ctx} onClose={() => setAccepting(null)} onSaved={apps.reload} />}
    </>
  );
}

export function InterviewsTab({ ctx }: { ctx: EmployeeContext }) {
  const toast = useToast();
  const [status, setStatus] = useState("Scheduled");
  const [page, setPage] = useState(1);
  const [completing, setCompleting] = useState<string | null>(null);
  const [score, setScore] = useState("");
  const [feedback, setFeedback] = useState("");
  const [formError, setFormError] = useState<string | null>(null);
  const q = useDepsQuery(() => recruitmentApi.interviews(status, page, 20), [status, page]);

  async function run(action: () => Promise<unknown>, done: string) {
    try {
      await action();
      toast.success(done);
      q.reload();
    } catch (cause) {
      toast.error(cause);
    }
  }

  async function submitComplete() {
    const value = Number(score);
    if (score.trim() === "" || !Number.isInteger(value) || value < 0 || value > 10) return setFormError("Score must be a whole number from 0 to 10.");
    if (feedback.length > 4000) return setFormError("Feedback cannot exceed 4000 characters.");
    const id = completing;
    if (!id) return;
    setCompleting(null);
    setScore("");
    setFeedback("");
    setFormError(null);
    await run(() => recruitmentApi.complete(id, value, feedback.trim() || null), "Interview completed.");
  }

  return (
    <Card title="Interviews">
      <div className="mb-4 w-48">
        <Field label="Status" htmlFor="iv-status">
          <select id="iv-status" className={inputClass} value={status} onChange={(e) => { setStatus(e.target.value); setPage(1); }}>
            <option value="">All</option>
            {["Scheduled", "Completed", "Cancelled"].map((s) => <option key={s}>{s}</option>)}
          </select>
        </Field>
      </div>
      {q.loading && !q.data && <Spinner />}
      {q.error && <ErrorAlert error={q.error} onRetry={q.reload} />}
      {q.data &&
        (q.data.items.length === 0 ? (
          <EmptyState message="No interviews found." />
        ) : (
          <>
            <Table headers={["When", "Interviewer", "Status", "Score", "Feedback", "Actions"]}>
              {q.data.items.map((i) => (
                <tr key={i.id}>
                  <td className={cellClass}>{formatDateTime(i.scheduledAt)} <span className="text-xs text-slate-500">({i.durationMinutes} min)</span></td>
                  <td className={cellClass}>{ctx.nameOf(i.interviewerId)}</td>
                  <td className={cellClass}><StatusBadge status={i.status === "Scheduled" ? "Submitted" : i.status === "Completed" ? "Approved" : "Rejected"} /><span className="sr-only">{humanize(i.status)}</span></td>
                  <td className={cellClass}>{i.score ?? "—"}</td>
                  <td className={`${cellClass} max-w-64 truncate`}>{i.feedback ?? "—"}</td>
                  <td className={cellClass}>
                    {i.status === "Scheduled" && (
                      <div className="flex gap-2">
                        <Button variant="secondary" onClick={() => setCompleting(i.id)}>Complete</Button>
                        <Button variant="danger" onClick={() => run(() => recruitmentApi.cancel(i.id), "Interview cancelled.")}>Cancel</Button>
                      </div>
                    )}
                  </td>
                </tr>
              ))}
            </Table>
            <Pager page={q.data.page} pageSize={q.data.pageSize} total={q.data.total} onPage={setPage} />
          </>
        ))}
      {completing && (
        <Dialog open title="Complete interview" onClose={() => setCompleting(null)}>
          <div className="space-y-3">
            <Field label="Score (0–10)" htmlFor="ivc-score" error={formError}>
              <input id="ivc-score" inputMode="numeric" className={inputClass} value={score} onChange={(e) => setScore(e.target.value)} />
            </Field>
            <Field label="Feedback" htmlFor="ivc-fb">
              <textarea id="ivc-fb" rows={4} maxLength={4000} className={inputClass} value={feedback} onChange={(e) => setFeedback(e.target.value)} />
            </Field>
            <div className="flex justify-end gap-2">
              <Button variant="secondary" onClick={() => setCompleting(null)}>Cancel</Button>
              <Button onClick={submitComplete}>Complete interview</Button>
            </div>
          </div>
        </Dialog>
      )}
    </Card>
  );
}
