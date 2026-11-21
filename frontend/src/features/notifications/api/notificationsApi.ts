import { apiRequest } from '@/lib/http/client';
import type { NotificationItem, NotificationPage, NotificationQuery } from '../types/notification';

/**
 * UC-CHUNG-05 · Hộp thư thông báo. Người nhận luôn lấy từ JWT/phiên ở BE, không gửi trong request.
 */
export const notificationsApi = {
  list: (_userId: string, { filter, page, pageSize }: NotificationQuery) =>
    apiRequest<NotificationPage>(`/notifications?filter=${filter}&page=${page}&pageSize=${pageSize}`),
  unreadCount: (_userId: string) =>
    apiRequest<{ count: number }>('/notifications/unread-count').then((r) => r.count),
  markRead: (_userId: string, id: string) =>
    apiRequest<NotificationItem>(`/notifications/${encodeURIComponent(id)}/read`, { method: 'POST', body: '{}' }),
  markAllRead: (_userId: string) =>
    apiRequest<{ updated: number }>('/notifications/read-all', { method: 'POST', body: '{}' }).then((r) => r.updated),
};
