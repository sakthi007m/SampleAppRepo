"use client";

import { useState } from "react";
import { useToast } from "@/components/toast";
import { Button, Card, EmptyState, ErrorAlert, PageHeader, Spinner } from "@/components/ui";
import { ActingBar, NeedActingEmployee, Pager, useEmployeeContext } from "@/components/modules/shared";
import { NotificationPreferences } from "@/components/modules/notification-preferences";
import { formatDateTime } from "@/lib/modules/format";
import { notificationApi } from "@/lib/modules/notifications";
import { useDepsQuery } from "@/lib/modules/use-module-query";

export default function NotificationsPage() {
  const ctx = useEmployeeContext();
  const toast = useToast();
  const [unreadOnly, setUnreadOnly] = useState(false);
  const [page, setPage] = useState(1);
  const [busy, setBusy] = useState(false);
  const q = useDepsQuery(
    () => (ctx.actingId ? notificationApi.list(unreadOnly, page, 20) : Promise.resolve(null)),
    [ctx.actingId, unreadOnly, page],
  );

  async function markRead(id: string) {
    try {
      await notificationApi.markRead(id);
      q.reload();
    } catch (cause) {
      toast.error(cause);
    }
  }

  async function markAll() {
    setBusy(true);
    try {
      const count = await notificationApi.markAllRead();
      toast.success(`${count} notification${count === 1 ? "" : "s"} marked as read.`);
      q.reload();
    } catch (cause) {
      toast.error(cause);
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      <PageHeader title="Notifications" subtitle="Your in-app notifications, newest first." />
      <ActingBar ctx={ctx} />
      {!ctx.actingId ? (
        <NeedActingEmployee what="see notifications" />
      ) : (
        <Card>
          <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
            <label className="inline-flex items-center gap-2 text-sm text-slate-700">
              <input type="checkbox" checked={unreadOnly} onChange={(e) => { setUnreadOnly(e.target.checked); setPage(1); }} />
              Unread only
            </label>
            <Button variant="secondary" disabled={busy} onClick={markAll}>
              Mark all as read
            </Button>
          </div>
          {q.loading && !q.data && <Spinner />}
          {q.error && <ErrorAlert error={q.error} onRetry={q.reload} />}
          {q.data &&
            (q.data.items.length === 0 ? (
              <EmptyState message={unreadOnly ? "No unread notifications." : "You have no notifications."} />
            ) : (
              <>
                <ul className="divide-y divide-slate-100">
                  {q.data.items.map((n) => (
                    <li key={n.id} className="flex items-start justify-between gap-3 py-3">
                      <div>
                        <p className={`text-sm ${n.isRead ? "text-slate-700" : "font-semibold text-slate-900"}`}>
                          {!n.isRead && <span className="mr-2 inline-block h-2 w-2 rounded-full bg-indigo-600" aria-label="Unread" />}
                          {n.title}
                        </p>
                        {n.message && <p className="mt-0.5 text-sm text-slate-600">{n.message}</p>}
                        <p className="mt-0.5 text-xs text-slate-500">
                          {n.type} · {formatDateTime(n.createdAt)}
                        </p>
                      </div>
                      {!n.isRead && (
                        <Button variant="secondary" onClick={() => markRead(n.id)} aria-label={`Mark "${n.title}" as read`}>
                          Mark read
                        </Button>
                      )}
                    </li>
                  ))}
                </ul>
                <Pager page={q.data.page} pageSize={q.data.pageSize} total={q.data.total} onPage={setPage} />
              </>
            ))}
        </Card>
      )}
      {ctx.actingId && (
        <div className="mt-6">
          <NotificationPreferences key={ctx.actingId} />
        </div>
      )}
    </>
  );
}
