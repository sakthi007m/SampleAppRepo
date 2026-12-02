"use client";

import { useState, type FormEvent } from "react";
import { describeError } from "@/lib/api";
import { useToast } from "@/components/toast";
import { Button, Card, EmptyState, ErrorAlert, Field, PageHeader, Spinner, Table, cellClass, inputClass } from "@/components/ui";
import { ActingBar, Dialog, FormErrors, NeedActingEmployee, Pager, Tabs, useEmployeeContext, type EmployeeContext } from "@/components/modules/shared";
import { formatDate, humanize } from "@/lib/modules/format";
import { goalTransitions, performanceApi, type Goal, type Review, type ReviewCycle } from "@/lib/modules/performance";
import { useDepsQuery } from "@/lib/modules/use-module-query";
import { fullName } from "@/lib/hooks";

type Tab = "goals" | "reviews" | "team" | "cycles";

const reviewLabel = (s: Review["status"]) => (s === "Submitted" ? "Finalized" : s);

function Pill({ text, tone = "slate" }: { text: string; tone?: "slate" | "blue" | "green" | "red" }) {
  const tones = { slate: "bg-slate-100 text-slate-700", blue: "bg-blue-100 text-blue-800", green: "bg-emerald-100 text-emerald-800", red: "bg-red-100 text-red-800" };
  return <span className={`inline-block rounded-full px-2.5 py-0.5 text-xs font-medium ${tones[tone]}`}>{text}</span>;
}

function GoalForm({ employeeId, onClose, onSaved }: { employeeId: string; onClose: () => void; onSaved: () => void }) {
  const toast = useToast();
  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [dueDate, setDueDate] = useState("");
  const [errors, setErrors] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const problems: string[] = [];
    if (title.trim() === "") problems.push("Title is required.");
    if (title.length > 250) problems.push("Title cannot exceed 250 characters.");
    if (description.length > 4000) problems.push("Description cannot exceed 4000 characters.");
    setErrors(problems);
    if (problems.length > 0) return;
    setBusy(true);
    try {
      await performanceApi.createGoal(employeeId, title.trim(), description.trim() || null, dueDate || null);
      toast.success("Goal created.");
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
    <Dialog open title="New goal" onClose={onClose}>
      <form onSubmit={onSubmit} noValidate className="space-y-3">
        <Field label="Title" htmlFor="goal-title">
          <input id="goal-title" maxLength={250} className={inputClass} value={title} onChange={(e) => setTitle(e.target.value)} />
        </Field>
        <Field label="Description" htmlFor="goal-desc">
          <textarea id="goal-desc" rows={3} maxLength={4000} className={inputClass} value={description} onChange={(e) => setDescription(e.target.value)} />
        </Field>
        <Field label="Due date" htmlFor="goal-due">
          <input id="goal-due" type="date" className={inputClass} value={dueDate} onChange={(e) => setDueDate(e.target.value)} />
        </Field>
        <FormErrors errors={errors} />
        <div className="flex justify-end gap-2">
          <Button variant="secondary" onClick={onClose}>Cancel</Button>
          <Button type="submit" disabled={busy}>{busy ? "Saving…" : "Create goal"}</Button>
        </div>
      </form>
    </Dialog>
  );
}

function GoalRow({ goal, onChanged }: { goal: Goal; onChanged: () => void }) {
  const toast = useToast();
  const [progress, setProgress] = useState(String(goal.progressPercent));
  const [busy, setBusy] = useState(false);
  const closed = goal.status === "Completed" || goal.status === "Cancelled";

  async function run(action: () => Promise<unknown>, done: string) {
    setBusy(true);
    try {
      await action();
      toast.success(done);
      onChanged();
    } catch (cause) {
      toast.error(cause);
    } finally {
      setBusy(false);
    }
  }

  function saveProgress() {
    const value = Number(progress);
    if (progress.trim() === "" || !Number.isFinite(value) || value < 0 || value > 100) {
      toast.error(new Error("Progress must be a number from 0 to 100."));
      return;
    }
    void run(() => performanceApi.updateProgress(goal.id, value, goal.version), "Progress updated.");
  }

  return (
    <li className="rounded-lg border border-slate-200 bg-white p-4">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div>
          <h3 className="font-medium text-slate-900">{goal.title}</h3>
          {goal.description && <p className="mt-1 text-sm text-slate-600">{goal.description}</p>}
          <p className="mt-1 text-xs text-slate-500">Due {formatDate(goal.dueDate)}</p>
        </div>
        <Pill text={humanize(goal.status)} tone={goal.status === "Completed" ? "green" : goal.status === "Cancelled" ? "red" : "blue"} />
      </div>
      <div className="mt-3 h-2 overflow-hidden rounded-full bg-slate-100" role="progressbar" aria-valuenow={goal.progressPercent} aria-valuemin={0} aria-valuemax={100} aria-label={`Progress of ${goal.title}`}>
        <div className="h-full bg-indigo-600" style={{ width: `${goal.progressPercent}%` }} />
      </div>
      <p className="mt-1 text-xs text-slate-500">{goal.progressPercent}% complete</p>
      {!closed && (
        <div className="mt-3 flex flex-wrap items-end gap-3">
          <div className="w-28">
            <Field label="Progress %" htmlFor={`prog-${goal.id}`}>
              <input id={`prog-${goal.id}`} inputMode="decimal" className={inputClass} value={progress} onChange={(e) => setProgress(e.target.value)} />
            </Field>
          </div>
          <Button variant="secondary" disabled={busy} onClick={saveProgress}>Update</Button>
          {goalTransitions[goal.status].map((s) => (
            <Button key={s} variant={s === "Cancelled" ? "danger" : "secondary"} disabled={busy} onClick={() => run(() => performanceApi.setGoalStatus(goal.id, s), `Goal marked ${humanize(s)}.`)}>
              Mark {humanize(s)}
            </Button>
          ))}
        </div>
      )}
    </li>
  );
}

function GoalsTab({ employeeId }: { employeeId: string }) {
  const [page, setPage] = useState(1);
  const [creating, setCreating] = useState(false);
  const q = useDepsQuery(() => performanceApi.goals(employeeId, page, 10), [employeeId, page]);
  return (
    <Card title="Goals">
      <div className="mb-4 flex justify-end">
        <Button onClick={() => setCreating(true)}>New goal</Button>
      </div>
      {q.loading && !q.data && <Spinner />}
      {q.error && <ErrorAlert error={q.error} onRetry={q.reload} />}
      {q.data &&
        (q.data.items.length === 0 ? (
          <EmptyState message="No goals yet." />
        ) : (
          <>
            <ul className="space-y-3">
              {q.data.items.map((g) => (
                <GoalRow key={`${g.id}-${g.updatedAt}`} goal={g} onChanged={q.reload} />
              ))}
            </ul>
            <Pager page={q.data.page} pageSize={q.data.pageSize} total={q.data.total} onPage={setPage} />
          </>
        ))}
      {creating && <GoalForm employeeId={employeeId} onClose={() => setCreating(false)} onSaved={q.reload} />}
    </Card>
  );
}

function ReviewCard({ review, ctx, onChanged }: { review: Review; ctx: EmployeeContext; onChanged: () => void }) {
  const toast = useToast();
  const [self, setSelf] = useState(review.selfAssessment ?? "");
  const [feedback, setFeedback] = useState(review.managerFeedback ?? "");
  const [rating, setRating] = useState(review.rating === null ? "" : String(review.rating));
  const [busy, setBusy] = useState(false);
  const draft = review.status === "Draft";
  const isSubject = ctx.actingId === review.employeeId;
  const isReviewer = ctx.actingId === review.reviewerId;

  async function run(action: () => Promise<unknown>, done: string) {
    setBusy(true);
    try {
      await action();
      toast.success(done);
      onChanged();
    } catch (cause) {
      toast.error(cause);
    } finally {
      setBusy(false);
    }
  }

  function saveSelf() {
    const text = self.trim();
    if (text === "" || text.length > 1800) return toast.error(new Error("Self-assessment is required (max 1800 characters)."));
    void run(() => performanceApi.selfAssessment(review.id, text, review.version), "Self-assessment saved.");
  }

  function saveFeedback() {
    const text = feedback.trim();
    if (text === "" || text.length > 1800) return toast.error(new Error("Feedback is required (max 1800 characters)."));
    const value = rating.trim() === "" ? null : Number(rating);
    if (value !== null && (!Number.isFinite(value) || value < 0 || value > 10)) return toast.error(new Error("Rating must be between 0 and 10."));
    void run(() => performanceApi.managerFeedback(review.id, text, value, review.version), "Manager feedback saved.");
  }

  return (
    <li className="rounded-lg border border-slate-200 bg-white p-4">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div>
          <h3 className="font-medium text-slate-900">
            {formatDate(review.periodStart)} – {formatDate(review.periodEnd)}
          </h3>
          <p className="text-xs text-slate-500">
            {ctx.nameOf(review.employeeId)} · reviewer {ctx.nameOf(review.reviewerId)}
          </p>
          <p className="text-xs text-slate-500">
            {[
              review.selfAssessedAt && `Self-assessed ${formatDate(review.selfAssessedAt)}`,
              review.finalizedAt && `Finalized ${formatDate(review.finalizedAt)}`,
              review.acknowledgedAt && `Acknowledged ${formatDate(review.acknowledgedAt)}`,
            ]
              .filter(Boolean)
              .join(" · ")}
          </p>
        </div>
        <Pill text={reviewLabel(review.status)} tone={draft ? "slate" : review.status === "Acknowledged" ? "green" : "blue"} />
      </div>

      <div className="mt-3 grid gap-4 md:grid-cols-2">
        <div>
          <Field label="Self-assessment" htmlFor={`self-${review.id}`}>
            <textarea id={`self-${review.id}`} rows={4} maxLength={1800} className={inputClass} disabled={!draft || !isSubject} value={self} onChange={(e) => setSelf(e.target.value)} />
          </Field>
          {draft && isSubject && <Button className="mt-2" disabled={busy} onClick={saveSelf}>Save self-assessment</Button>}
        </div>
        <div>
          <Field label="Manager feedback" htmlFor={`fb-${review.id}`} hint={draft && isSubject ? "Hidden from you until the review is finalized." : undefined}>
            <textarea id={`fb-${review.id}`} rows={4} maxLength={1800} className={inputClass} disabled={!draft || !isReviewer} value={feedback} onChange={(e) => setFeedback(e.target.value)} />
          </Field>
          <div className="mt-2 w-40">
            <Field label="Rating (0–10, entered by hand)" htmlFor={`rating-${review.id}`}>
              <input id={`rating-${review.id}`} inputMode="decimal" className={inputClass} disabled={!draft || !isReviewer} value={rating} onChange={(e) => setRating(e.target.value)} />
            </Field>
          </div>
          {draft && isReviewer && (
            <div className="mt-2 flex flex-wrap gap-2">
              <Button disabled={busy} onClick={saveFeedback}>Save feedback</Button>
              <Button variant="secondary" disabled={busy} onClick={() => run(() => performanceApi.finalize(review.id, review.version), "Review finalized.")}>
                Finalize
              </Button>
            </div>
          )}
        </div>
      </div>
      {review.status === "Submitted" && isSubject && (
        <Button className="mt-3" disabled={busy} onClick={() => run(() => performanceApi.acknowledge(review.id, review.version), "Review acknowledged.")}>
          Acknowledge review
        </Button>
      )}
    </li>
  );
}

function ReviewForm({ ctx, onClose, onSaved }: { ctx: EmployeeContext; onClose: () => void; onSaved: () => void }) {
  const toast = useToast();
  const [employeeId, setEmployeeId] = useState("");
  const [cycleId, setCycleId] = useState("");
  const [start, setStart] = useState("");
  const [end, setEnd] = useState("");
  const [errors, setErrors] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);
  const cycles = useDepsQuery(() => performanceApi.cycles(1, 100), []);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const problems: string[] = [];
    if (employeeId === "") problems.push("Choose an employee.");
    if (cycleId === "" && (start === "" || end === "")) problems.push("Choose a cycle or enter both period dates.");
    else if (cycleId === "" && end < start) problems.push("The period end must not be before its start.");
    setErrors(problems);
    if (problems.length > 0) return;
    setBusy(true);
    try {
      await performanceApi.createReview(employeeId, cycleId ? { cycleId } : { periodStart: start, periodEnd: end });
      toast.success("Draft review created.");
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
    <Dialog open title="New review" onClose={onClose}>
      <form onSubmit={onSubmit} noValidate className="space-y-3">
        <Field label="Employee" htmlFor="rev-emp">
          <select id="rev-emp" className={inputClass} value={employeeId} onChange={(e) => setEmployeeId(e.target.value)}>
            <option value="">Select an employee…</option>
            {ctx.employees.map((e) => (
              <option key={e.id} value={e.id}>{fullName(e)}</option>
            ))}
          </select>
        </Field>
        <Field label="Review cycle" htmlFor="rev-cycle" hint="The period comes from the cycle. Or leave empty and enter dates.">
          <select id="rev-cycle" className={inputClass} value={cycleId} onChange={(e) => setCycleId(e.target.value)}>
            <option value="">No cycle (custom period)</option>
            {cycles.data?.items.map((c) => (
              <option key={c.id} value={c.id}>{c.name}</option>
            ))}
          </select>
        </Field>
        <div className="grid gap-3 sm:grid-cols-2">
          <Field label="Period start" htmlFor="rev-start">
            <input id="rev-start" type="date" disabled={cycleId !== ""} className={inputClass} value={start} onChange={(e) => setStart(e.target.value)} />
          </Field>
          <Field label="Period end" htmlFor="rev-end">
            <input id="rev-end" type="date" disabled={cycleId !== ""} className={inputClass} value={end} onChange={(e) => setEnd(e.target.value)} />
          </Field>
        </div>
        <FormErrors errors={errors} />
        <div className="flex justify-end gap-2">
          <Button variant="secondary" onClick={onClose}>Cancel</Button>
          <Button type="submit" disabled={busy}>{busy ? "Creating…" : "Create review"}</Button>
        </div>
      </form>
    </Dialog>
  );
}

function ReviewsTab({ ctx, employeeId, team }: { ctx: EmployeeContext; employeeId: string; team: boolean }) {
  const [page, setPage] = useState(1);
  const [creating, setCreating] = useState(false);
  const q = useDepsQuery(
    () => (team ? performanceApi.teamReviews("", page, 10) : performanceApi.reviews(employeeId, page, 10)),
    [employeeId, team, page],
  );
  return (
    <Card title={team ? "Team reviews" : "Review history"}>
      {team && (
        <div className="mb-4 flex justify-end">
          <Button onClick={() => setCreating(true)}>New review</Button>
        </div>
      )}
      {q.loading && !q.data && <Spinner />}
      {q.error && <ErrorAlert error={q.error} onRetry={q.reload} />}
      {q.data &&
        (q.data.items.length === 0 ? (
          <EmptyState message="No reviews yet." />
        ) : (
          <>
            <ul className="space-y-3">
              {q.data.items.map((r) => (
                <ReviewCard key={`${r.id}-${r.updatedAt}`} review={r} ctx={ctx} onChanged={q.reload} />
              ))}
            </ul>
            <Pager page={q.data.page} pageSize={q.data.pageSize} total={q.data.total} onPage={setPage} />
          </>
        ))}
      {creating && <ReviewForm ctx={ctx} onClose={() => setCreating(false)} onSaved={q.reload} />}
    </Card>
  );
}

function CycleDialog({ cycle, onClose, onSaved }: { cycle: ReviewCycle | null; onClose: () => void; onSaved: () => void }) {
  const toast = useToast();
  const [name, setName] = useState(cycle?.name ?? "");
  const [start, setStart] = useState(cycle?.periodStart ?? "");
  const [end, setEnd] = useState(cycle?.periodEnd ?? "");
  const [selfDue, setSelfDue] = useState(cycle?.selfAssessmentDueOn ?? "");
  const [mgrDue, setMgrDue] = useState(cycle?.managerReviewDueOn ?? "");
  const [errors, setErrors] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const problems: string[] = [];
    if (name.trim() === "" || name.length > 100) problems.push("Name is required (max 100 characters).");
    if (!start || !end || !selfDue || !mgrDue) problems.push("All dates are required.");
    else {
      if (end < start) problems.push("The period end must not be before its start.");
      if (mgrDue < selfDue) problems.push("The manager review due date must not be before the self-assessment due date.");
    }
    setErrors(problems);
    if (problems.length > 0) return;
    const input = { name: name.trim(), periodStart: start, periodEnd: end, selfAssessmentDueOn: selfDue, managerReviewDueOn: mgrDue };
    setBusy(true);
    try {
      if (cycle) await performanceApi.updateCycle(cycle.id, input, cycle.version);
      else await performanceApi.createCycle(input);
      toast.success(cycle ? "Cycle updated." : "Cycle created.");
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
    <Dialog open title={cycle ? "Edit review cycle" : "New review cycle"} onClose={onClose}>
      <form onSubmit={onSubmit} noValidate className="space-y-3">
        <Field label="Name" htmlFor="cy-name">
          <input id="cy-name" maxLength={100} className={inputClass} value={name} onChange={(e) => setName(e.target.value)} />
        </Field>
        <div className="grid gap-3 sm:grid-cols-2">
          <Field label="Period start" htmlFor="cy-start">
            <input id="cy-start" type="date" className={inputClass} value={start} onChange={(e) => setStart(e.target.value)} />
          </Field>
          <Field label="Period end" htmlFor="cy-end">
            <input id="cy-end" type="date" className={inputClass} value={end} onChange={(e) => setEnd(e.target.value)} />
          </Field>
          <Field label="Self-assessment due" htmlFor="cy-self">
            <input id="cy-self" type="date" className={inputClass} value={selfDue} onChange={(e) => setSelfDue(e.target.value)} />
          </Field>
          <Field label="Manager review due" htmlFor="cy-mgr">
            <input id="cy-mgr" type="date" className={inputClass} value={mgrDue} onChange={(e) => setMgrDue(e.target.value)} />
          </Field>
        </div>
        <FormErrors errors={errors} />
        <div className="flex justify-end gap-2">
          <Button variant="secondary" onClick={onClose}>Cancel</Button>
          <Button type="submit" disabled={busy}>{busy ? "Saving…" : "Save cycle"}</Button>
        </div>
      </form>
    </Dialog>
  );
}

function CyclesTab() {
  const toast = useToast();
  const [page, setPage] = useState(1);
  const [editing, setEditing] = useState<ReviewCycle | null | "new">(null);
  const q = useDepsQuery(() => performanceApi.cycles(page, 10), [page]);

  async function remove(cycle: ReviewCycle) {
    if (!window.confirm(`Delete cycle "${cycle.name}"? This only works if it has no reviews.`)) return;
    try {
      await performanceApi.deleteCycle(cycle.id);
      toast.success("Cycle deleted.");
      q.reload();
    } catch (cause) {
      toast.error(cause);
    }
  }

  return (
    <Card title="Review cycles">
      <div className="mb-4 flex items-center justify-between gap-2">
        <p className="text-sm text-slate-500">Creating, editing and deleting cycles is limited to HR and admins.</p>
        <Button onClick={() => setEditing("new")}>New cycle</Button>
      </div>
      {q.loading && !q.data && <Spinner />}
      {q.error && <ErrorAlert error={q.error} onRetry={q.reload} />}
      {q.data &&
        (q.data.items.length === 0 ? (
          <EmptyState message="No review cycles yet." />
        ) : (
          <>
            <Table headers={["Name", "Period", "Self-assessment due", "Manager review due", "Actions"]}>
              {q.data.items.map((c) => (
                <tr key={c.id}>
                  <td className={cellClass}>{c.name}</td>
                  <td className={cellClass}>{formatDate(c.periodStart)} – {formatDate(c.periodEnd)}</td>
                  <td className={cellClass}>{formatDate(c.selfAssessmentDueOn)}</td>
                  <td className={cellClass}>{formatDate(c.managerReviewDueOn)}</td>
                  <td className={cellClass}>
                    <div className="flex gap-2">
                      <Button variant="secondary" onClick={() => setEditing(c)}>Edit</Button>
                      <Button variant="secondary" onClick={() => remove(c)}>Delete</Button>
                    </div>
                  </td>
                </tr>
              ))}
            </Table>
            <Pager page={q.data.page} pageSize={q.data.pageSize} total={q.data.total} onPage={setPage} />
          </>
        ))}
      {editing && <CycleDialog cycle={editing === "new" ? null : editing} onClose={() => setEditing(null)} onSaved={q.reload} />}
    </Card>
  );
}

export default function PerformancePage() {
  const ctx = useEmployeeContext();
  const [tab, setTab] = useState<Tab>("goals");

  return (
    <>
      <PageHeader title="Performance" subtitle="Goals and reviews for the acting employee." />
      <p className="mb-6 rounded-lg border border-amber-200 bg-amber-50 p-3 text-sm text-amber-900">
        There is no automated scoring. Ratings are entered by hand by the reviewer, and progress percentages are entered by the person
        updating the goal.
      </p>
      <ActingBar ctx={ctx} />
      <Tabs
        label="Performance sections"
        value={tab}
        onChange={setTab}
        tabs={[
          { id: "goals", label: "My goals" },
          { id: "reviews", label: "My reviews" },
          { id: "team", label: "Team reviews (manager)" },
          { id: "cycles", label: "Review cycles" },
        ]}
      />
      {!ctx.actingId ? (
        <NeedActingEmployee what="see performance data" />
      ) : tab === "goals" ? (
        <GoalsTab key={ctx.actingId} employeeId={ctx.actingId} />
      ) : tab === "cycles" ? (
        <CyclesTab />
      ) : tab === "reviews" ? (
        <ReviewsTab key={`r-${ctx.actingId}`} ctx={ctx} employeeId={ctx.actingId} team={false} />
      ) : (
        <ReviewsTab key={`t-${ctx.actingId}`} ctx={ctx} employeeId={ctx.actingId} team />
      )}
    </>
  );
}
