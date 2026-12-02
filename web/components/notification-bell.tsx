"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { api } from "@/lib/api";
import { useAuth } from "./auth-provider";

const REFRESH_MS = 60_000;

/** Shows the unread count; renders nothing when the notifications API is unavailable or no actor is known. */
export function NotificationBell() {
  const { employeeId } = useAuth();
  const [unread, setUnread] = useState<number | null>(null);

  useEffect(() => {
    if (!employeeId) return;
    let cancelled = false;
    const load = () =>
      api
        .getJson<{ unread: number }>("/api/notifications/unread-count")
        .then((result) => {
          if (!cancelled) setUnread(result.unread);
        })
        .catch(() => {
          if (!cancelled) setUnread(null);
        });
    load();
    const timer = window.setInterval(load, REFRESH_MS);
    return () => {
      cancelled = true;
      window.clearInterval(timer);
    };
  }, [employeeId]);

  if (!employeeId || unread === null) return null;

  return (
    <Link
      href="/notifications"
      aria-label={unread > 0 ? `Notifications, ${unread} unread` : "Notifications, none unread"}
      className="relative rounded-lg border border-slate-300 px-2.5 py-1.5 text-sm hover:bg-slate-100"
    >
      <span aria-hidden="true">🔔</span>
      {unread > 0 && (
        <span className="absolute -top-1.5 -right-1.5 min-w-5 rounded-full bg-red-600 px-1 text-center text-xs font-semibold text-[#fff]">
          {unread > 99 ? "99+" : unread}
        </span>
      )}
    </Link>
  );
}
