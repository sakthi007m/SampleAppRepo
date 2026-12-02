"use client";

import { createContext, useCallback, useContext, useState, type ReactNode } from "react";
import { describeError } from "@/lib/api";

interface ToastItem {
  id: number;
  kind: "success" | "error";
  title: string;
  detail: string | null;
}

interface ToastApi {
  success: (title: string) => void;
  error: (cause: unknown) => void;
}

const ToastContext = createContext<ToastApi | null>(null);
let nextId = 1;

export function ToastProvider({ children }: { children: ReactNode }) {
  const [items, setItems] = useState<ToastItem[]>([]);

  const dismiss = useCallback((id: number) => setItems((all) => all.filter((t) => t.id !== id)), []);

  const push = useCallback(
    (item: Omit<ToastItem, "id">) => {
      const id = nextId++;
      setItems((all) => [...all, { ...item, id }]);
      window.setTimeout(() => dismiss(id), item.kind === "error" ? 9000 : 4000);
    },
    [dismiss],
  );

  const api: ToastApi = {
    success: (title) => push({ kind: "success", title, detail: null }),
    error: (cause) => push({ kind: "error", ...describeError(cause) }),
  };

  return (
    <ToastContext.Provider value={api}>
      {children}
      <div className="fixed right-4 bottom-4 z-50 flex w-80 max-w-[calc(100vw-2rem)] flex-col gap-2" aria-live="polite">
        {items.map((t) => (
          <div
            key={t.id}
            role={t.kind === "error" ? "alert" : "status"}
            className={`rounded-lg border p-3 text-sm shadow-lg ${
              t.kind === "error" ? "border-red-200 bg-red-50 text-red-900" : "border-emerald-200 bg-emerald-50 text-emerald-900"
            }`}
          >
            <div className="flex items-start justify-between gap-2">
              <p className="font-semibold">{t.title}</p>
              <button type="button" onClick={() => dismiss(t.id)} aria-label="Dismiss notification" className="text-lg leading-none opacity-60 hover:opacity-100">
                ×
              </button>
            </div>
            {t.detail && <p className="mt-1">{t.detail}</p>}
          </div>
        ))}
      </div>
    </ToastContext.Provider>
  );
}

export function useToast(): ToastApi {
  const ctx = useContext(ToastContext);
  if (!ctx) throw new Error("useToast must be used inside <ToastProvider>.");
  return ctx;
}
