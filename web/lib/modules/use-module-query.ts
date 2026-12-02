"use client";

import { useCallback, useEffect, useState, useSyncExternalStore } from "react";
import { useQuery, type QueryState } from "@/lib/hooks";
import { getStoredActorId, loadSession, storeActorId } from "@/lib/auth";

/** Re-runs the fetcher when `deps` change. Wraps the shared useQuery with a memoised fetcher. */
export function useDepsQuery<T>(fetcher: () => Promise<T>, deps: readonly unknown[]): QueryState<T> {
  // eslint-disable-next-line react-hooks/exhaustive-deps
  const stable = useCallback(fetcher, deps);
  return useQuery(stable);
}

const listeners = new Set<() => void>();

function subscribe(listener: () => void): () => void {
  listeners.add(listener);
  window.addEventListener("storage", listener);
  return () => {
    listeners.delete(listener);
    window.removeEventListener("storage", listener);
  };
}

function readStored(): string {
  return loadSession()?.employeeId ?? getStoredActorId() ?? "";
}

/** The signed-in employee, else the employee chosen in the acting-as picker (auth disabled); shared with the shell. */
export function useActingEmployeeId(): [string, (id: string) => void] {
  const id = useSyncExternalStore(subscribe, readStored, () => "");
  const set = useCallback((next: string) => {
    storeActorId(next === "" ? null : next);
    listeners.forEach((l) => l());
  }, []);
  return [id, set];
}

/** Ticks every second so elapsed-time displays stay live. Returns epoch milliseconds. */
export function useNow(intervalMs = 1000): number {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    const timer = window.setInterval(() => setNow(Date.now()), intervalMs);
    return () => window.clearInterval(timer);
  }, [intervalMs]);
  return now;
}
