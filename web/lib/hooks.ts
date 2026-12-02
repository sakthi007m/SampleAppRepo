"use client";

import { useCallback, useEffect, useState } from "react";
import { describeError, type Paged } from "./api";
import type { PagingState } from "@/components/data-table";

export interface QueryState<T> {
  data: T | null;
  error: { title: string; detail: string | null } | null;
  loading: boolean;
  reload: () => void;
}

/** Runs `fetcher` on mount and whenever it changes; pass a stable (module-level or memoised) function. */
export function useQuery<T>(fetcher: () => Promise<T>): QueryState<T> {
  const [data, setData] = useState<T | null>(null);
  const [error, setError] = useState<QueryState<T>["error"]>(null);
  const [loading, setLoading] = useState(true);
  const [version, setVersion] = useState(0);

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    fetcher()
      .then((result) => {
        if (cancelled) return;
        setData(result);
        setError(null);
      })
      .catch((cause) => {
        if (!cancelled) setError(describeError(cause));
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });
    return () => {
      cancelled = true;
    };
  }, [fetcher, version]);

  const reload = useCallback(() => setVersion((v) => v + 1), []);
  return { data, error, loading, reload };
}

/** Hours must be positive, at most 24 and have at most two decimals. Returns an error message or null. */
export function validateHours(raw: string): string | null {
  const text = raw.trim();
  if (text === "") return "Hours are required.";
  if (!/^\d+(\.\d{1,2})?$/.test(text)) return "Hours must be a number with at most 2 decimals.";
  const value = Number(text);
  if (value <= 0) return "Hours must be greater than 0.";
  if (value > 24) return "Hours cannot exceed 24.";
  return null;
}

export function isMonday(isoDate: string): boolean {
  const [year, month, day] = isoDate.split("-").map(Number);
  return new Date(Date.UTC(year, month - 1, day)).getUTCDay() === 1;
}

export function addDays(isoDate: string, days: number): string {
  const [year, month, day] = isoDate.split("-").map(Number);
  return new Date(Date.UTC(year, month - 1, day + days)).toISOString().slice(0, 10);
}

export function fullName(e: { firstName: string | null; lastName: string | null } | undefined): string {
  return e ? `${e.firstName ?? ""} ${e.lastName ?? ""}`.trim() : "—";
}

export function useDebounced<T>(value: T, delayMs = 300): T {
  const [debounced, setDebounced] = useState(value);
  useEffect(() => {
    const timer = window.setTimeout(() => setDebounced(value), delayMs);
    return () => window.clearTimeout(timer);
  }, [value, delayMs]);
  return debounced;
}

/**
 * Server-paged query. `load` must be stable (wrap it in useCallback over the filters) and `filterKey`
 * must change whenever the filters do, which sends the table back to page 1.
 */
export function usePaged<T>(load: (page: number, pageSize: number) => Promise<Paged<T>>, filterKey: string, pageSize = 20) {
  const [state, setState] = useState({ key: filterKey, page: 1 });
  const page = state.key === filterKey ? state.page : 1;
  const fetcher = useCallback(() => load(page, pageSize), [load, page, pageSize]);
  const query = useQuery(fetcher);
  const setPage = useCallback((next: number) => setState({ key: filterKey, page: next }), [filterKey]);
  const paging: PagingState = { page, pageSize, total: query.data?.total ?? 0, onPageChange: setPage };
  return { ...query, rows: query.data?.items ?? null, paging };
}
