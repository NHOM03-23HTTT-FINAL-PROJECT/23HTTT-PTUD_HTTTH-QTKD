import type { PriceVersion } from '../PriceVersionsPanel';
import type { BadgeTone } from '@/components/status-badge/StatusBadge';
import type { AlertTone } from '@/components/feedback/Alert';
import { formatDate } from '@/utils/format';

/** SYS-PRC-03 · trạng thái gửi chính thức của từng bên, suy ra từ nhật ký gửi (readiness.deliveries). */
export type Party = 'customer' | 'accounting';
export type PartyLog = {
  party: Party;
  state: 'None' | 'Sent' | 'Failed' | 'Waiting';
  at?: string;
  by?: string;
  recipient?: string;
  version?: number;
};

export const PARTY_LABEL: Record<Party, string> = { customer: 'Khách hàng', accounting: 'Phòng Kế toán' };

export function partyLog(version: PriceVersion, party: Party): PartyLog {
  const rows = version.readiness.deliveries.filter((d) => d.party === party);
  const sent = rows.find((d) => d.state === 'Sent');
  const last = sent ?? rows.filter((d) => d.state !== 'Cancelled').at(-1);
  if (!last) return { party, state: 'None' };
  const state = last.state === 'Sent' ? 'Sent' : last.state === 'Failed' ? 'Failed' : 'Waiting';
  return { party, state, at: last.at, by: last.by, recipient: last.recipient, version: last.version };
}

export function resultBadge(log: PartyLog): { label: string; tone: BadgeTone } {
  if (log.state === 'Sent') return { label: 'Đã gửi', tone: 'success' };
  if (log.state === 'Waiting') return { label: 'Chờ đối soát', tone: 'warning' };
  if (log.state === 'Failed') return { label: log.party === 'customer' ? 'Gửi thất bại' : 'Chưa lưu nhật ký', tone: 'danger' };
  return { label: 'Chưa gửi', tone: 'neutral' };
}

export type OfficialBanner = { tone: AlertTone; title: string; body: string };

/** Thông báo đầu trang theo từng khung Figma 3.1 – 3.x. Trả null khi bảng giá không thuộc phạm vi gửi chính thức. */
export function officialBanner(v: PriceVersion): OfficialBanner | null {
  const customer = partyLog(v, 'customer');
  const accounting = partyLog(v, 'accounting');
  const dt = (log: PartyLog) => (log.at ? new Date(log.at).toLocaleString('vi-VN') : '');
  if (v.status === 'Effective' && customer.state === 'Sent' && accounting.state === 'Sent') {
    return { tone: 'success', title: 'Đã gửi đủ và đến ngày bắt đầu – bảng giá đang áp dụng',
      body: 'Ngày bắt đầu đã đến nên khi đủ nhật ký gửi, hệ thống thực hiện ngay việc đưa bảng giá vào áp dụng theo US-PRC-11.' };
  }
  if (v.status !== 'Approved') return null;
  if (customer.state === 'Waiting' || accounting.state === 'Waiting') {
    return { tone: 'warning', title: 'Đang chờ đối soát kết quả gửi',
      body: 'Chưa xác nhận được kết quả gửi email. Kiểm tra nhật ký máy chủ thư trước khi gửi lại; nhật ký thành công của bên còn lại được giữ nguyên.' };
  }
  if (customer.state === 'Failed') {
    return { tone: 'danger', title: 'Chưa gửi được cho khách hàng',
      body: `Không gửi được tới ${customer.recipient ?? 'người nhận'} lúc ${dt(customer)}. Chưa ghi nhận hoàn tất điều kiện gửi; bảng giá giữ Đã duyệt và chưa chuyển Đang áp dụng. Nhật ký gửi Phòng Kế toán được giữ nguyên.` };
  }
  if (accounting.state === 'Failed') {
    return { tone: 'danger', title: 'Chưa lưu được nhật ký gửi Phòng Kế toán',
      body: `Việc gửi Phòng Kế toán lúc ${dt(accounting)} chưa lưu được nhật ký thành công nên chưa ghi nhận hoàn tất điều kiện gửi; bảng giá giữ Đã duyệt. Hoàn tất việc gửi và ghi nhận nhật ký cho bên này; nhật ký khách hàng được giữ nguyên.` };
  }
  if (customer.state === 'Sent' && accounting.state === 'Sent') {
    return { tone: 'success', title: 'Đã gửi đủ cho cả hai bên – chờ đến ngày bắt đầu áp dụng',
      body: `Hoàn tất điều kiện gửi lúc ${dt(accounting.at && customer.at && accounting.at > customer.at ? accounting : customer)} (không yêu cầu hai bên xác nhận đã nhận). Bảng giá được đưa vào áp dụng theo US-PRC-11 khi đến ngày bắt đầu ${formatDate(v.from)}.` };
  }
  if (customer.state === 'Sent') {
    return { tone: 'info', title: 'Đã gửi cho khách hàng – còn thiếu Phòng Kế toán',
      body: `Nhật ký gửi khách hàng đã lưu lúc ${dt(customer)}. Cần gửi tiếp cho Phòng Kế toán; chưa đủ nhật ký nên bảng giá giữ Đã duyệt và chưa chuyển Đang áp dụng.` };
  }
  if (accounting.state === 'Sent') {
    return { tone: 'info', title: 'Đã có nhật ký gửi thành công cho Phòng Kế toán – tiếp tục gửi cho khách hàng',
      body: `Hệ thống giữ nguyên nhật ký đã có (${dt(accounting)}); chỉ cần gửi tiếp cho bên còn thiếu để hoàn tất điều kiện gửi.` };
  }
  return { tone: 'success', title: 'Đã được Ban Giám đốc phê duyệt – cần gửi chính thức',
    body: `Nội dung bản trình đã bị khóa. Gửi cho khách hàng (email) và Phòng Kế toán (nội bộ); chỉ khi đủ nhật ký gửi của cả hai bên, bảng giá mới được đưa vào áp dụng từ ${formatDate(v.from)} (US-PRC-11).` };
}

export function defaultMessage(v: PriceVersion, party: Party, recipientName: string, customerName: string): string {
  const from = formatDate(v.from);
  if (party === 'accounting') return `Gửi Phòng Kế toán bảng giá ${v.code} (${customerName}) đã được phê duyệt, áp dụng từ ${from}.`;
  const base = `Kính gửi ${recipientName ? 'chị/anh ' + recipientName : 'quý khách hàng'}, ABC Logistics gửi kèm bảng giá ${v.code} đã được phê duyệt, áp dụng từ ${from}.`;
  return v.sourceCode ? `Kính gửi ${recipientName ? 'chị/anh ' + recipientName : 'quý khách hàng'}, bảng giá ${v.code} áp dụng từ ${from}; bảng giá cũ ${v.sourceCode} thôi áp dụng từ ngày này.` : base;
}

