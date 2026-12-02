import { ApiError } from "@/lib/api";
import { authHeaders } from "@/lib/auth";

interface Problem {
  title?: string | null;
  detail?: string | null;
  errors?: Record<string, string[]>;
}

export interface Paged<T> {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
}

export interface Versioned<T> {
  data: T;
  etag: string | null;
}

export type QueryParams = Record<string, string | number | boolean | null | undefined>;

export function buildQuery(params: QueryParams): string {
  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value === undefined || value === null || value === "") continue;
    search.set(key, String(value));
  }
  const text = search.toString();
  return text === "" ? "" : `?${text}`;
}

async function failure(response: Response, method: string, path: string): Promise<ApiError> {
  let problem: Problem | null = null;
  try {
    problem = (await response.json()) as Problem;
  } catch {
    problem = null;
  }
  const title = problem?.title ?? `${method} ${path} failed (${response.status})`;
  const fieldErrors = problem?.errors ? Object.values(problem.errors).flat() : [];
  return new ApiError(response.status, title, problem?.detail ?? null, fieldErrors);
}

/** Sends a JSON request and returns the body together with the ETag header (if any). */
export async function send<T>(
  method: string,
  path: string,
  options: { body?: unknown; ifMatch?: string | null; headers?: Record<string, string> } = {},
): Promise<Versioned<T>> {
  const headers: Record<string, string> = { ...authHeaders(), ...options.headers };
  if (options.body !== undefined) headers["Content-Type"] = "application/json";
  if (options.ifMatch) headers["If-Match"] = options.ifMatch;

  let response: Response;
  try {
    response = await fetch(path, {
      method,
      headers,
      body: options.body === undefined ? undefined : JSON.stringify(options.body),
      cache: "no-store",
    });
  } catch (cause) {
    const reason = cause instanceof Error ? cause.message : "unknown network error";
    throw new ApiError(0, "Cannot reach the PeopleHub API", reason);
  }
  if (!response.ok) throw await failure(response, method, path);
  const etag = response.headers.get("ETag");
  if (response.status === 204) return { data: undefined as T, etag };
  return { data: (await response.json()) as T, etag };
}

export async function get<T>(path: string, params: QueryParams = {}): Promise<T> {
  return (await send<T>("GET", path + buildQuery(params))).data;
}

export async function post<T>(path: string, body?: unknown): Promise<T> {
  return (await send<T>("POST", path, { body })).data;
}

/** Normalises list responses that may be a bare array or a paged envelope. */
export function toPaged<T>(raw: Paged<T> | T[], page: number, pageSize: number): Paged<T> {
  if (Array.isArray(raw)) return { items: raw, total: raw.length, page, pageSize };
  return raw;
}
