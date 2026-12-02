import { get, post, send, toPaged, type Paged } from "./http";

export type ExpenseStatus = "Draft" | "Submitted" | "Approved" | "Rejected" | "Reimbursed";
export const expenseStatuses: ExpenseStatus[] = ["Draft", "Submitted", "Approved", "Rejected", "Reimbursed"];
export const expenseCategories = ["Travel", "Meals", "Accommodation", "Equipment", "Training", "Other"];

/** Mirrors the backend default (ExpenseOptions); the server stays the authority. */
export const RECEIPT_REQUIRED_ABOVE = 75;
export const MAX_AMOUNT = 1_000_000;

export interface Expense {
  id: string;
  employeeId: string;
  category: string;
  amount: number;
  currency: string;
  expenseDate: string;
  description: string | null;
  receiptReference: string | null;
  status: ExpenseStatus;
  approvedById: string | null;
  createdAt: string;
  updatedAt: string;
  rejectionReason: string | null;
  reimbursedAt: string | null;
  reimbursedById: string | null;
}

export interface ExpenseHistoryEntry {
  id: string;
  actorId: string;
  action: string;
  reason: string | null;
  createdAt: string;
}

export interface SubmitExpenseInput {
  employeeId: string;
  category: string;
  amount: number;
  currency: string;
  expenseDate: string;
  description?: string | null;
  receiptReference?: string | null;
}

export interface ExpenseTotal {
  currency: string;
  status: ExpenseStatus;
  count: number;
  total: number;
}
export interface ExpenseCategoryTotal {
  category: string;
  currency: string;
  count: number;
  total: number;
}
export interface ExpenseSummary {
  from: string | null;
  to: string | null;
  byStatus: ExpenseTotal[];
  byCategory: ExpenseCategoryTotal[];
}

export const expenseApi = {
  submit: (input: SubmitExpenseInput) => post<Expense>("/api/expenses", input),

  async mine(status: string, page: number, pageSize: number): Promise<Paged<Expense>> {
    return toPaged(await get<Paged<Expense> | Expense[]>("/api/expenses/mine", { status, page, pageSize }), page, pageSize);
  },

  async list(status: string, page: number, pageSize: number): Promise<Paged<Expense>> {
    return toPaged(await get<Paged<Expense> | Expense[]>("/api/expenses", { status, page, pageSize }), page, pageSize);
  },

  approve: (id: string) => post<Expense>(`/api/expenses/${id}/approve`),
  reject: (id: string, reason: string) => post<Expense>(`/api/expenses/${id}/reject`, { reason }),

  async reimburse(id: string, idempotencyKey: string): Promise<Expense> {
    return (await send<Expense>("POST", `/api/expenses/${id}/reimburse`, { headers: { "Idempotency-Key": idempotencyKey } })).data;
  },

  history: (id: string) => get<ExpenseHistoryEntry[]>(`/api/expenses/${id}/history`),

  summary: (from: string, to: string) => get<ExpenseSummary>("/api/expenses/reports/summary", { from, to }),
};
