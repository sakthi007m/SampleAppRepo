import { get, post, send, toPaged, type Paged } from "./http";

export type GoalStatus = "NotStarted" | "InProgress" | "Completed" | "Cancelled";
export type ReviewStatus = "Draft" | "Submitted" | "Acknowledged";

export const goalTransitions: Record<GoalStatus, GoalStatus[]> = {
  NotStarted: ["InProgress", "Cancelled"],
  InProgress: ["Completed", "Cancelled"],
  Completed: [],
  Cancelled: [],
};

export interface Goal {
  id: string;
  employeeId: string;
  reviewId: string | null;
  title: string;
  description: string | null;
  dueDate: string | null;
  progressPercent: number;
  status: GoalStatus;
  createdAt: string;
  updatedAt: string;
  version: string | null;
}

export interface ReviewCycle {
  id: string;
  name: string;
  periodStart: string;
  periodEnd: string;
  selfAssessmentDueOn: string;
  managerReviewDueOn: string;
  createdAt: string;
  updatedAt: string;
  version: string;
}

export type ReviewCycleInput = Pick<ReviewCycle, "name" | "periodStart" | "periodEnd" | "selfAssessmentDueOn" | "managerReviewDueOn">;

export interface Review {
  id: string;
  employeeId: string;
  reviewerId: string;
  periodStart: string;
  periodEnd: string;
  status: ReviewStatus;
  selfAssessment: string | null;
  managerFeedback: string | null;
  rating: number | null;
  createdAt: string;
  updatedAt: string;
  cycleId: string | null;
  selfAssessedAt: string | null;
  finalizedAt: string | null;
  acknowledgedAt: string | null;
  version: string | null;
}

const base = "/api/performance";

async function paged<T>(path: string, params: Record<string, string | number>, page: number, pageSize: number): Promise<Paged<T>> {
  return toPaged(await get<Paged<T> | T[]>(path, { ...params, page, pageSize }), page, pageSize);
}

export const performanceApi = {
  goals: (employeeId: string, page: number, pageSize: number) =>
    paged<Goal>(`${base}/employees/${employeeId}/goals`, {}, page, pageSize),
  createGoal: (employeeId: string, title: string, description: string | null, dueDate: string | null) =>
    post<Goal>(`${base}/goals`, { employeeId, title, description, dueDate }),
  async updateProgress(id: string, progressPercent: number, version?: string | null): Promise<Goal> {
    return (await send<Goal>("PUT", `${base}/goals/${id}/progress`, { body: { progressPercent }, ifMatch: version })).data;
  },
  async setGoalStatus(id: string, status: GoalStatus): Promise<Goal> {
    return (await send<Goal>("PUT", `${base}/goals/${id}/status`, { body: { status } })).data;
  },

  reviews: (employeeId: string, page: number, pageSize: number) =>
    paged<Review>(`${base}/employees/${employeeId}/reviews`, {}, page, pageSize),
  teamReviews: (status: string, page: number, pageSize: number) => paged<Review>(`${base}/reviews/team`, { status }, page, pageSize),
  createReview: (employeeId: string, period: { cycleId: string } | { periodStart: string; periodEnd: string }) =>
    post<Review>(`${base}/reviews`, { employeeId, ...period }),
  async selfAssessment(id: string, text: string, version: string | null): Promise<Review> {
    return (await send<Review>("PUT", `${base}/reviews/${id}/self-assessment`, { body: { selfAssessment: text }, ifMatch: version })).data;
  },
  async managerFeedback(id: string, feedback: string, rating: number | null, version: string | null): Promise<Review> {
    return (await send<Review>("PUT", `${base}/reviews/${id}/manager-feedback`, { body: { feedback, rating }, ifMatch: version })).data;
  },
  async finalize(id: string, version: string | null): Promise<Review> {
    return (await send<Review>("POST", `${base}/reviews/${id}/finalize`, { ifMatch: version })).data;
  },
  async acknowledge(id: string, version: string | null): Promise<Review> {
    return (await send<Review>("POST", `${base}/reviews/${id}/acknowledge`, { ifMatch: version })).data;
  },

  cycles: (page: number, pageSize: number) => paged<ReviewCycle>(`${base}/cycles`, {}, page, pageSize),
  createCycle: (input: ReviewCycleInput) => post<ReviewCycle>(`${base}/cycles`, input),
  async updateCycle(id: string, input: ReviewCycleInput, version: string): Promise<ReviewCycle> {
    return (await send<ReviewCycle>("PUT", `${base}/cycles/${id}`, { body: input, ifMatch: version })).data;
  },
  async deleteCycle(id: string): Promise<void> {
    await send<void>("DELETE", `${base}/cycles/${id}`);
  },
};
