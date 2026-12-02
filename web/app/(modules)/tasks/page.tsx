"use client";

import { useState } from "react";
import { api } from "@/lib/api";
import { useQuery } from "@/lib/hooks";
import { Button, Card, Field, PageHeader, inputClass } from "@/components/ui";
import { ActingBar, NeedActingEmployee, Tabs, useEmployeeContext } from "@/components/modules/shared";
import { TaskBoard, TaskEditor, TaskList, TaskResults, type TaskCtx } from "@/components/modules/tasks-panels";
import { taskApi, taskPriorities, taskStatusLabels, taskStatuses, type TaskItem } from "@/lib/modules/tasks";
import { useDepsQuery } from "@/lib/modules/use-module-query";

type Tab = "board" | "list" | "mine";

export default function TasksPage() {
  const ctx = useEmployeeContext();
  const projects = useQuery(api.listProjects);
  const [tab, setTab] = useState<Tab>("board");
  const [projectId, setProjectId] = useState("");
  const [assigneeId, setAssigneeId] = useState("");
  const [status, setStatus] = useState("");
  const [priority, setPriority] = useState("");
  const [overdueOnly, setOverdueOnly] = useState(false);
  const [q, setQ] = useState("");
  const [page, setPage] = useState(1);
  const [editor, setEditor] = useState<{ task: TaskItem | null } | null>(null);

  const pageSize = tab === "board" ? 100 : 20;
  const tasks = useDepsQuery(() => {
    if (tab === "mine") return ctx.actingId ? taskApi.mine(ctx.actingId, page, pageSize) : Promise.resolve(null);
    return taskApi.search({ projectId, assigneeId, status: tab === "list" ? status : "", priority, q }, page, pageSize, overdueOnly);
  }, [tab, ctx.actingId, projectId, assigneeId, status, priority, q, overdueOnly, page, pageSize]);

  const projectList = projects.data ?? [];
  const taskCtx: TaskCtx = {
    employees: ctx,
    projects: projectList,
    projectName: (id) => projectList.find((p) => p.id === id)?.name ?? id.slice(0, 8),
    onChanged: tasks.reload,
    onEdit: (task) => setEditor({ task }),
  };


  function resetPage<T>(setter: (v: T) => void) {
    return (v: T) => {
      setter(v);
      setPage(1);
    };
  }

  return (
    <>
      <PageHeader title="Tasks" subtitle="Track work across projects on a board or in a list." />
      <ActingBar ctx={ctx} />
      <div className="mb-4 flex justify-end">
        <Button onClick={() => setEditor({ task: null })}>New task</Button>
      </div>
      <Tabs
        label="Task views"
        value={tab}
        onChange={(t) => {
          setTab(t);
          setPage(1);
        }}
        tabs={[
          { id: "board", label: "Board" },
          { id: "list", label: "List" },
          { id: "mine", label: "My tasks" },
        ]}
      />
      {tab !== "mine" && (
        <Card className="mb-5">
          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
            <Field label="Project" htmlFor="f-project">
              <select id="f-project" className={inputClass} value={projectId} onChange={(e) => resetPage(setProjectId)(e.target.value)}>
                <option value="">All projects</option>
                {projectList.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.name}
                  </option>
                ))}
              </select>
            </Field>
            <Field label="Assignee" htmlFor="f-assignee">
              <select id="f-assignee" className={inputClass} value={assigneeId} onChange={(e) => resetPage(setAssigneeId)(e.target.value)}>
                <option value="">Anyone</option>
                {ctx.employees.map((e) => (
                  <option key={e.id} value={e.id}>
                    {e.firstName} {e.lastName}
                  </option>
                ))}
              </select>
            </Field>
            {tab === "list" && (
              <Field label="Status" htmlFor="f-status">
                <select id="f-status" className={inputClass} value={status} onChange={(e) => resetPage(setStatus)(e.target.value)} disabled={overdueOnly}>
                  <option value="">Any status</option>
                  {taskStatuses.map((s) => (
                    <option key={s} value={s}>
                      {taskStatusLabels[s]}
                    </option>
                  ))}
                </select>
              </Field>
            )}
            {(
              <Field label="Priority" htmlFor="f-priority">
                <select id="f-priority" className={inputClass} value={priority} onChange={(e) => resetPage(setPriority)(e.target.value)}>
                  <option value="">Any priority</option>
                  {taskPriorities.map((p) => (
                    <option key={p} value={p}>
                      {p}
                    </option>
                  ))}
                </select>
              </Field>
            )}
            <Field label="Search" htmlFor="f-q">
              <input id="f-q" type="search" className={inputClass} value={q} onChange={(e) => resetPage(setQ)(e.target.value)} disabled={overdueOnly} />
            </Field>
          </div>
          <label className="mt-3 inline-flex items-center gap-2 text-sm text-slate-700">
            <input type="checkbox" checked={overdueOnly} onChange={(e) => resetPage(setOverdueOnly)(e.target.checked)} />
            Overdue only
          </label>
        </Card>
      )}
      {tab === "mine" && !ctx.actingId ? (
        <NeedActingEmployee what="see your tasks" />
      ) : (
        <TaskResults
          state={{ ...tasks, data: tasks.data }}
          onPage={setPage}
          render={(items) =>
            tab === "board" ? (
              <TaskBoard tasks={items} ctx={taskCtx} />
            ) : (
              <Card>
                <TaskList tasks={items} ctx={taskCtx} />
              </Card>
            )
          }
        />
      )}
      {editor && (
        <TaskEditor
          key={editor.task?.id ?? "new"}
          open
          task={editor.task}
          projects={projectList}
          employees={ctx.employees}
          defaultProjectId={projectId}
          actingId={ctx.actingId}
          nameOf={ctx.nameOf}
          onClose={() => setEditor(null)}
          onSaved={tasks.reload}
        />
      )}
    </>
  );
}
