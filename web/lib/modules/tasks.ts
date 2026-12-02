import { getStoredActorId } from "@/lib/auth";
import { get, send, toPaged, type Paged, type Versioned } from "./http";

export type TaskStatus = "Todo" | "InProgress" | "Blocked" | "InReview" | "Done" | "Cancelled";
export type TaskPriority = "Low" | "Medium" | "High" | "Critical";

export const taskStatuses: TaskStatus[] = ["Todo", "InProgress", "Blocked", "InReview", "Done", "Cancelled"];
export const taskPriorities: TaskPriority[] = ["Low", "Medium", "High", "Critical"];

export const taskStatusLabels: Record<TaskStatus, string> = {
  Todo: "Not started",
  InProgress: "In progress",
  Blocked: "Blocked",
  InReview: "In review",
  Done: "Completed",
  Cancelled: "Cancelled",
};

/** Mirrors the backend workflow; the API stays the authority and answers 409 (shown to the user) for a disallowed move. */
export const taskTransitions: Record<TaskStatus, TaskStatus[]> = {
  Todo: ["InProgress", "Cancelled"],
  InProgress: ["Blocked", "InReview", "Done", "Cancelled"],
  Blocked: ["InProgress", "Cancelled"],
  InReview: ["InProgress", "Done", "Cancelled"],
  Done: [],
  Cancelled: [],
};

export interface TaskItem {
  id: string;
  projectId: string;
  title: string;
  description: string | null;
  assigneeId: string | null;
  status: TaskStatus;
  dueDate: string | null;
  estimatedHours: number;
  isOverdue: boolean;
  createdAt: string;
  updatedAt: string;
  priority: TaskPriority;
  progressPercent: number;
  version: string;
}

export interface TaskComment {
  id: string;
  taskId: string;
  authorId: string;
  body: string;
  createdAt: string;
}

export interface TaskActivity {
  id: string;
  taskId: string;
  actorId: string | null;
  action: string;
  oldValue: string | null;
  newValue: string | null;
  createdAt: string;
}

export interface TaskFilter {
  projectId?: string;
  assigneeId?: string;
  status?: string;
  priority?: string;
  q?: string;
  sort?: string;
  desc?: boolean;
}

export interface CreateTaskInput {
  title: string;
  description?: string | null;
  assigneeId?: string | null;
  dueDate?: string | null;
  estimatedHours?: number | null;
  priority?: TaskPriority | null;
}

export interface UpdateTaskInput {
  title?: string;
  description?: string | null;
  dueDate?: string | null;
  clearDueDate?: boolean;
  estimatedHours?: number | null;
  priority?: TaskPriority | null;
  progressPercent?: number | null;
}

function actorOrNull(): string | null {
  return getStoredActorId();
}

export const taskApi = {
  async search(filter: TaskFilter, page: number, pageSize: number, overdueOnly = false): Promise<Paged<TaskItem>> {
    const path = overdueOnly ? "/api/tasks/overdue" : "/api/tasks";
    const params = overdueOnly
      ? { projectId: filter.projectId, assigneeId: filter.assigneeId, page, pageSize }
      : { ...filter, page, pageSize };
    return toPaged(await get<Paged<TaskItem> | TaskItem[]>(path, params), page, pageSize);
  },

  async mine(employeeId: string, page: number, pageSize: number): Promise<Paged<TaskItem>> {
    return toPaged(await get<Paged<TaskItem> | TaskItem[]>("/api/tasks/mine", { employeeId, page, pageSize }), page, pageSize);
  },

  get: (id: string): Promise<Versioned<TaskItem>> => send<TaskItem>("GET", `/api/tasks/${id}`),

  async comments(id: string, page: number, pageSize: number): Promise<Paged<TaskComment>> {
    return toPaged(await get<Paged<TaskComment> | TaskComment[]>(`/api/tasks/${id}/comments`, { page, pageSize }), page, pageSize);
  },
  addComment: async (id: string, body: string, authorEmployeeId: string) =>
    (await send<TaskComment>("POST", `/api/tasks/${id}/comments`, { body: { body, authorEmployeeId: authorEmployeeId || null } })).data,
  async activity(id: string, page: number, pageSize: number): Promise<Paged<TaskActivity>> {
    return toPaged(await get<Paged<TaskActivity>| TaskActivity[]>(`/api/tasks/${id}/activity`, { page, pageSize }), page, pageSize);
  },

  create: async (projectId: string, input: CreateTaskInput) =>
    (await send<TaskItem>("POST", `/api/projects/${projectId}/tasks`, { body: input })).data,

  update: (id: string, input: UpdateTaskInput, etag: string) =>
    send<TaskItem>("PUT", `/api/tasks/${id}`, { body: { ...input, actorEmployeeId: actorOrNull() }, ifMatch: etag }),

  assign: (id: string, assigneeId: string | null, etag: string) =>
    send<TaskItem>("PUT", `/api/tasks/${id}/assignee`, { body: { assigneeId, actorEmployeeId: actorOrNull() }, ifMatch: etag }),

  changeStatus: async (id: string, status: TaskStatus, actorEmployeeId: string) =>
    (await send<TaskItem>("POST", `/api/tasks/${id}/status`, { body: { status, actorEmployeeId: actorEmployeeId || null } })).data,
};
