"use client";

import { useState, type FormEvent } from "react";
import { useDepsQuery } from "@/lib/modules/use-module-query";
import { describeError, ApiError, type Employee, type Project } from "@/lib/api";
import { useToast } from "@/components/toast";
import { Button, EmptyState, ErrorAlert, Field, Spinner, Table, cellClass, inputClass } from "@/components/ui";
import { taskApi, taskPriorities, taskStatusLabels, taskStatuses, taskTransitions, type TaskItem, type TaskPriority, type TaskStatus } from "@/lib/modules/tasks";
import { formatDate, formatDateTime } from "@/lib/modules/format";
import { Dialog, FormErrors, Pager, type EmployeeContext } from "./shared";

const statusStyles: Record<TaskStatus, string> = {
  Todo: "bg-slate-100 text-slate-700",
  InProgress: "bg-blue-100 text-blue-800",
  Blocked: "bg-amber-100 text-amber-800",
  InReview: "bg-violet-100 text-violet-800",
  Done: "bg-emerald-100 text-emerald-800",
  Cancelled: "bg-red-100 text-red-800",
};

export function TaskStatusBadge({ status }: { status: TaskStatus }) {
  return (
    <span className={`inline-block rounded-full px-2.5 py-0.5 text-xs font-medium ${statusStyles[status] ?? statusStyles.Todo}`}>
      {taskStatusLabels[status] ?? status}
    </span>
  );
}

export interface TaskCtx {
  employees: EmployeeContext;
  projects: Project[];
  projectName: (id: string) => string;
  onChanged: () => void;
  onEdit: (task: TaskItem) => void;
}

/** Status dropdown limited to valid next states. Failures (409 etc.) are surfaced as toasts with the API message. */
function StatusControl({ task, ctx }: { task: TaskItem; ctx: TaskCtx }) {
  const toast = useToast();
  const [busy, setBusy] = useState(false);
  const next = taskTransitions[task.status] ?? [];
  if (next.length === 0) return <span className="text-xs text-slate-500">Final</span>;

  async function move(status: TaskStatus) {
    setBusy(true);
    try {
      await taskApi.changeStatus(task.id, status, ctx.employees.actingId);
      toast.success(`Moved to ${taskStatusLabels[status]}.`);
    } catch (cause) {
      toast.error(cause);
    } finally {
      setBusy(false);
      ctx.onChanged();
    }
  }

  return (
    <select
      aria-label={`Change status of ${task.title}`}
      className={`${inputClass} py-1 text-xs`}
      disabled={busy}
      value=""
      onChange={(e) => e.target.value && move(e.target.value as TaskStatus)}
    >
      <option value="">Move to…</option>
      {next.map((s) => (
        <option key={s} value={s}>
          {taskStatusLabels[s]}
        </option>
      ))}
    </select>
  );
}

function PriorityTag({ task }: { task: TaskItem }) {
  return <span className="rounded bg-slate-100 px-1.5 py-0.5 text-xs text-slate-700">{task.priority}</span>;
}

export function TaskBoard({ tasks, ctx }: { tasks: TaskItem[]; ctx: TaskCtx }) {
  return (
    <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
      {taskStatuses.map((status) => {
        const column = tasks.filter((t) => t.status === status);
        return (
          <section key={status} aria-label={`${taskStatusLabels[status]} tasks`} className="rounded-xl border border-slate-200 bg-slate-100/60 p-3">
            <h3 className="mb-3 flex items-center justify-between text-sm font-semibold text-slate-800">
              {taskStatusLabels[status]}
              <span className="rounded-full bg-white px-2 text-xs text-slate-600">{column.length}</span>
            </h3>
            <ul className="space-y-2">
              {column.map((t) => (
                <li key={t.id} className="rounded-lg border border-slate-200 bg-white p-3 text-sm shadow-sm">
                  <div className="flex items-start justify-between gap-2">
                    <button type="button" onClick={() => ctx.onEdit(t)} className="text-left font-medium text-indigo-700 hover:underline">
                      {t.title}
                    </button>
                    <PriorityTag task={t} />
                  </div>
                  <p className="mt-1 text-xs text-slate-500">
                    {ctx.projectName(t.projectId)} · {ctx.employees.nameOf(t.assigneeId) === "—" ? "Unassigned" : ctx.employees.nameOf(t.assigneeId)}
                  </p>
                  {t.progressPercent > 0 && <p className="text-xs text-slate-500">{t.progressPercent}% done</p>}
                  {t.dueDate && (
                    <p className={`text-xs ${t.isOverdue ? "font-medium text-red-700" : "text-slate-500"}`}>
                      Due {formatDate(t.dueDate)}
                      {t.isOverdue && " · overdue"}
                    </p>
                  )}
                  <div className="mt-2">
                    <StatusControl task={t} ctx={ctx} />
                  </div>
                </li>
              ))}
              {column.length === 0 && <li className="py-3 text-center text-xs text-slate-400">No tasks</li>}
            </ul>
          </section>
        );
      })}
    </div>
  );
}

export function TaskList({ tasks, ctx }: { tasks: TaskItem[]; ctx: TaskCtx }) {
  if (tasks.length === 0) return <EmptyState message="No tasks match these filters." />;
  return (
    <Table headers={["Task", "Project", "Assignee", "Status", "Due", "Priority", "Actions"]}>
      {tasks.map((t) => (
        <tr key={t.id}>
          <td className={cellClass}>
            <button type="button" onClick={() => ctx.onEdit(t)} className="text-left font-medium text-indigo-700 hover:underline">
              {t.title}
            </button>
          </td>
          <td className={cellClass}>{ctx.projectName(t.projectId)}</td>
          <td className={cellClass}>{t.assigneeId ? ctx.employees.nameOf(t.assigneeId) : "Unassigned"}</td>
          <td className={cellClass}>
            <TaskStatusBadge status={t.status} />
          </td>
          <td className={`${cellClass} ${t.isOverdue ? "font-medium text-red-700" : ""}`}>
            {formatDate(t.dueDate)}
            {t.isOverdue && " (overdue)"}
          </td>
          <td className={cellClass}>{t.priority}</td>
          <td className={cellClass}>
            <StatusControl task={t} ctx={ctx} />
          </td>
        </tr>
      ))}
    </Table>
  );
}

export function TaskResults({
  state,
  render,
  onPage,
}: {
  state: { loading: boolean; error: { title: string; detail: string | null } | null; reload: () => void; data: { items: TaskItem[]; page: number; pageSize: number; total: number } | null };
  render: (items: TaskItem[]) => React.ReactNode;
  onPage: (page: number) => void;
}) {
  return (
    <>
      {state.loading && !state.data && <Spinner />}
      {state.error && <ErrorAlert error={state.error} onRetry={state.reload} />}
      {state.data && (
        <>
          {render(state.data.items)}
          <Pager page={state.data.page} pageSize={state.data.pageSize} total={state.data.total} onPage={onPage} />
        </>
      )}
    </>
  );
}

interface EditorProps {
  open: boolean;
  task: TaskItem | null;
  projects: Project[];
  employees: Employee[];
  defaultProjectId: string;
  actingId: string;
  nameOf: (id: string | null | undefined) => string;
  onClose: () => void;
  onSaved: () => void;
}

export function TaskEditor({ open, task, projects, employees, defaultProjectId, actingId, nameOf, onClose, onSaved }: EditorProps) {
  const toast = useToast();
  const editing = task !== null;
  const [projectId, setProjectId] = useState(task?.projectId ?? defaultProjectId);
  const [title, setTitle] = useState(task?.title ?? "");
  const [description, setDescription] = useState(task?.description ?? "");
  const [assigneeId, setAssigneeId] = useState(task?.assigneeId ?? "");
  const [dueDate, setDueDate] = useState(task?.dueDate?.slice(0, 10) ?? "");
  const [hours, setHours] = useState(task ? String(task.estimatedHours) : "");
  const [priority, setPriority] = useState<TaskPriority>(task?.priority ?? "Medium");
  const [progress, setProgress] = useState(task ? String(task.progressPercent) : "0");
  const [errors, setErrors] = useState<string[]>([]);
  const [stale, setStale] = useState(false);
  const [busy, setBusy] = useState(false);

  function validate(): string[] {
    const problems: string[] = [];
    if (!editing && projectId === "") problems.push("Choose a project.");
    if (title.trim() === "") problems.push("Title is required.");
    if (title.length > 250) problems.push("Title cannot exceed 250 characters.");
    if (description.length > 4000) problems.push("Description cannot exceed 4000 characters.");
    if (hours.trim() !== "") {
      const n = Number(hours);
      if (!Number.isFinite(n) || n < 0 || n > 9999) problems.push("Estimated hours must be between 0 and 9999.");
    }
    const pct = Number(progress);
    if (editing && (progress.trim() === "" || !Number.isInteger(pct) || pct < 0 || pct > 100)) problems.push("Progress must be a whole number from 0 to 100.");
    return problems;
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const problems = validate();
    setErrors(problems);
    if (problems.length > 0) return;
    setBusy(true);
    setStale(false);
    const estimatedHours = hours.trim() === "" ? null : Number(hours);
    try {
      if (!editing) {
        await taskApi.create(projectId, {
          title: title.trim(),
          description: description.trim() || null,
          assigneeId: assigneeId || null,
          dueDate: dueDate || null,
          estimatedHours,
          priority,
        });
        toast.success("Task created.");
      } else {
        const current = await taskApi.get(task.id);
        let etag = current.etag;
        if (!etag) throw new Error("The API did not return an ETag for this task, so it cannot be edited safely.");
        const updated = await taskApi.update(
          task.id,
          {
            title: title.trim(),
            description: description.trim(),
            dueDate: dueDate || null,
            clearDueDate: dueDate === "" && task.dueDate !== null,
            estimatedHours,
            priority,
            progressPercent: Number(progress),
          },
          etag,
        );
        etag = updated.etag ?? etag;
        if ((task.assigneeId ?? "") !== assigneeId) await taskApi.assign(task.id, assigneeId || null, etag);
        toast.success("Task updated.");
      }
      onSaved();
      onClose();
    } catch (cause) {
      if (cause instanceof ApiError && (cause.status === 412 || cause.status === 428)) setStale(true);
      const d = describeError(cause);
      setErrors([d.detail ? `${d.title}: ${d.detail}` : d.title]);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog open={open} title={editing ? "Edit task" : "New task"} onClose={onClose}>
      <form onSubmit={onSubmit} noValidate className="space-y-3">
        {!editing && (
          <Field label="Project" htmlFor="task-project">
            <select id="task-project" className={inputClass} value={projectId} onChange={(e) => setProjectId(e.target.value)}>
              <option value="">Select a project…</option>
              {projects.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.name}
                </option>
              ))}
            </select>
          </Field>
        )}
        <Field label="Title" htmlFor="task-title">
          <input id="task-title" maxLength={250} className={inputClass} value={title} onChange={(e) => setTitle(e.target.value)} />
        </Field>
        <Field label="Description" htmlFor="task-desc">
          <textarea id="task-desc" rows={3} maxLength={4000} className={inputClass} value={description} onChange={(e) => setDescription(e.target.value)} />
        </Field>
        <div className="grid gap-3 sm:grid-cols-2">
          <Field label="Assignee" htmlFor="task-assignee" hint="Must be an active member of the project.">
            <select id="task-assignee" className={inputClass} value={assigneeId} onChange={(e) => setAssigneeId(e.target.value)}>
              <option value="">Unassigned</option>
              {employees.map((e) => (
                <option key={e.id} value={e.id}>
                  {e.firstName} {e.lastName}
                </option>
              ))}
            </select>
          </Field>
          <Field label="Due date" htmlFor="task-due">
            <input id="task-due" type="date" className={inputClass} value={dueDate} onChange={(e) => setDueDate(e.target.value)} />
          </Field>
          <Field label="Estimated hours" htmlFor="task-hours">
            <input id="task-hours" inputMode="decimal" className={inputClass} value={hours} onChange={(e) => setHours(e.target.value)} />
          </Field>
          <Field label="Priority" htmlFor="task-priority">
            <select id="task-priority" className={inputClass} value={priority} onChange={(e) => setPriority(e.target.value as TaskPriority)}>
              {taskPriorities.map((p) => (
                <option key={p} value={p}>
                  {p}
                </option>
              ))}
            </select>
          </Field>
          {editing && (
            <Field label="Progress %" htmlFor="task-progress">
              <input id="task-progress" inputMode="numeric" className={inputClass} value={progress} onChange={(e) => setProgress(e.target.value)} />
            </Field>
          )}
        </div>
        <FormErrors errors={errors} />
        {stale && (
          <p className="text-sm text-amber-800">
            Someone else changed this task. Close the dialog, reopen the task to load the latest version and try again.
          </p>
        )}
        <div className="flex justify-end gap-2 pt-2">
          <Button variant="secondary" onClick={onClose}>
            Cancel
          </Button>
          <Button type="submit" disabled={busy}>
            {busy ? "Saving…" : editing ? "Save changes" : "Create task"}
          </Button>
        </div>
      </form>
      {editing && <TaskDiscussion taskId={task.id} actingId={actingId} nameOf={nameOf} />}
    </Dialog>
  );
}

function TaskDiscussion({ taskId, actingId, nameOf }: { taskId: string; actingId: string; nameOf: (id: string | null | undefined) => string }) {
  const toast = useToast();
  const [view, setView] = useState<"comments" | "activity">("comments");
  const [body, setBody] = useState("");
  const [bodyError, setBodyError] = useState<string | null>(null);
  const comments = useDepsQuery(() => taskApi.comments(taskId, 1, 50), [taskId]);
  const activity = useDepsQuery(() => taskApi.activity(taskId, 1, 50), [taskId]);

  async function addComment(event: FormEvent) {
    event.preventDefault();
    const text = body.trim();
    if (text === "") return setBodyError("Write a comment first.");
    if (text.length > 4000) return setBodyError("Comments cannot exceed 4000 characters.");
    setBodyError(null);
    try {
      await taskApi.addComment(taskId, text, actingId);
      setBody("");
      comments.reload();
      activity.reload();
    } catch (cause) {
      toast.error(cause);
    }
  }

  return (
    <div className="mt-5 border-t border-slate-200 pt-4">
      <div role="tablist" aria-label="Task discussion" className="mb-3 flex gap-2 text-sm">
        {(["comments", "activity"] as const).map((v) => (
          <button key={v} type="button" role="tab" aria-selected={view === v} onClick={() => setView(v)} className={`rounded-lg px-3 py-1 ${view === v ? "bg-indigo-50 font-medium text-indigo-700" : "text-slate-600"}`}>
            {v === "comments" ? "Comments" : "Activity"}
          </button>
        ))}
      </div>
      {view === "comments" ? (
        <>
          {comments.loading && !comments.data && <Spinner />}
          {comments.error && <ErrorAlert error={comments.error} onRetry={comments.reload} />}
          {comments.data && comments.data.items.length === 0 && <EmptyState message="No comments yet." />}
          <ul className="max-h-48 space-y-2 overflow-y-auto">
            {comments.data?.items.map((c) => (
              <li key={c.id} className="rounded-lg bg-slate-50 p-2 text-sm">
                <p className="text-xs text-slate-500">{nameOf(c.authorId)} · {formatDateTime(c.createdAt)}</p>
                <p className="whitespace-pre-wrap text-slate-800">{c.body}</p>
              </li>
            ))}
          </ul>
          <form onSubmit={addComment} noValidate className="mt-3 space-y-2">
            <Field label="Add a comment" htmlFor="task-comment" error={bodyError}>
              <textarea id="task-comment" rows={2} maxLength={4000} className={inputClass} value={body} onChange={(e) => setBody(e.target.value)} />
            </Field>
            <Button type="submit" variant="secondary">Post comment</Button>
          </form>
        </>
      ) : (
        <>
          {activity.loading && !activity.data && <Spinner />}
          {activity.error && <ErrorAlert error={activity.error} onRetry={activity.reload} />}
          {activity.data && activity.data.items.length === 0 && <EmptyState message="No activity yet." />}
          <ul className="max-h-48 space-y-1 overflow-y-auto text-sm">
            {activity.data?.items.map((a) => (
              <li key={a.id} className="text-slate-700">
                <span className="text-xs text-slate-500">{formatDateTime(a.createdAt)} · {nameOf(a.actorId)}</span>
                <br />
                {a.action}
                {(a.oldValue || a.newValue) && <span className="text-slate-500"> {a.oldValue ?? "—"} → {a.newValue ?? "—"}</span>}
              </li>
            ))}
          </ul>
        </>
      )}
    </div>
  );
}
