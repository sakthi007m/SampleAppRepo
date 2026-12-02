import { get, post, send, toPaged, type Paged } from "./http";

export interface AppNotification {
  id: string;
  recipientId: string;
  type: string;
  title: string;
  message: string | null;
  isRead: boolean;
  readAt: string | null;
  payload: string | null;
  createdAt: string;
}

export interface NotificationPreference {
  type: string;
  inAppEnabled: boolean;
  emailEnabled: boolean;
  pushEnabled: boolean;
}

export const notificationApi = {
  async list(unreadOnly: boolean, page: number, pageSize: number): Promise<Paged<AppNotification>> {
    const raw = await get<Paged<AppNotification> | AppNotification[]>("/api/notifications", { unreadOnly: unreadOnly ? true : undefined, page, pageSize });
    return toPaged(raw, page, pageSize);
  },
  unreadCount: async () => (await get<{ unread: number }>("/api/notifications/unread-count")).unread,
  markRead: (id: string) => post<AppNotification>(`/api/notifications/${id}/read`),
  markAllRead: async () => (await post<{ marked: number }>("/api/notifications/read-all")).marked,
  preferences: () => get<NotificationPreference[]>("/api/notifications/preferences"),
  async savePreference(pref: NotificationPreference): Promise<NotificationPreference> {
    return (await send<NotificationPreference>("PUT", "/api/notifications/preferences", { body: pref })).data;
  },
};
