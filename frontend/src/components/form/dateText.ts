export type DateKind = 'date' | 'month' | 'datetime-local';

export const isDateKind = (type?: string): type is DateKind => type === 'date' || type === 'month' || type === 'datetime-local';

export const DATE_PLACEHOLDER: Record<DateKind, string> = {
  date: 'dd/mm/yyyy', month: 'mm/yyyy', 'datetime-local': 'dd/mm/yyyy hh:mm',
};

const pad = (value: number, size = 2) => String(value).padStart(size, '0');

/** Bỏ phần giây bằng 0 để so sánh hai cách viết cùng một thời điểm. */
export const normalizeIso = (iso: string) => iso.replace(/^(.{10}T\d{2}:\d{2}):00(\.0+)?$/, '$1');

export function formatDateText(kind: DateKind, iso: string): string {
  if (!iso) return '';
  const [date, time] = normalizeIso(iso).split('T');
  const day = date.split('-').reverse().join('/');
  return kind === 'datetime-local' && time ? `${day} ${time}` : day;
}

/** Trả về giá trị ISO như ô nhập gốc của trình duyệt; chuỗi rỗng khi chưa đủ hoặc không có thật. */
export function parseDateText(kind: DateKind, text: string): string {
  const value = text.trim();
  if (kind === 'month') {
    const match = /^(\d{1,2})\/(\d{4})$/.exec(value);
    const month = Number(match?.[1]);
    return match && month >= 1 && month <= 12 && Number(match[2]) > 0 ? `${match[2]}-${pad(month)}` : '';
  }
  const match = /^(\d{1,2})\/(\d{1,2})\/(\d{4})(?:\s+(\d{1,2}):(\d{2})(?::(\d{2}))?)?$/.exec(value);
  if (!match) return '';
  const [day, month, year] = [Number(match[1]), Number(match[2]), Number(match[3])];
  if (year < 1 || month < 1 || month > 12 || day < 1 || day > daysInMonth(year, month)) return '';
  const date = `${match[3]}-${pad(month)}-${pad(day)}`;
  if (kind === 'date') return match[4] === undefined ? date : '';
  if (match[4] === undefined || Number(match[4]) > 23 || Number(match[5]) > 59 || Number(match[6] ?? 0) > 59) return '';
  return normalizeIso(`${date}T${pad(Number(match[4]))}:${match[5]}${match[6] ? `:${match[6]}` : ''}`);
}

/** Tự thêm dấu phân cách khi gõ tiếp hoặc dán liền các chữ số. */
export function completeTyping(kind: DateKind, previous: string, typed: string): string {
  const next = typed.replace(/([/ :])\1+/g, '$1');
  if (next.length <= previous.length) return next;
  if (/^\d{2,}$/.test(next)) {
    if (kind === 'month') return `${next.slice(0, 2)}/${next.slice(2)}`;
    const date = `${next.slice(0, 2)}/${next.slice(2, 4)}${next.length >= 4 ? '/' : ''}${next.slice(4, 8)}`;
    return next.length > 8 ? completeTyping(kind, '', `${date} ${next.slice(8, 10)}`) + next.slice(10) : date;
  }
  if (kind !== 'month' && /^\d{2}\/\d{2}$/.test(next)) return `${next}/`;
  if (kind !== 'datetime-local') return next;
  if (/^\d{2}\/\d{2}\/\d{4}$/.test(next)) return `${next} `;
  return /^\d{2}\/\d{2}\/\d{4} \d{2}$/.test(next) ? `${next}:` : next;
}

export const daysInMonth = (year: number, month: number) =>
  month === 2 ? (year % 4 === 0 && year % 100 !== 0) || year % 400 === 0 ? 29 : 28 : [4, 6, 9, 11].includes(month) ? 30 : 31;

/** Dịch ngày "yyyy-mm-dd" theo số ngày hoặc số tháng, giữ ngày cuối tháng hợp lệ. */
export function shiftDate(date: string, { days = 0, months = 0 }: { days?: number; months?: number }): string {
  const [year, month, day] = date.split('-').map(Number);
  const index = year * 12 + month - 1 + months;
  const nextYear = Math.floor(index / 12);
  const nextMonth = index % 12 + 1;
  if (nextYear < 1 || nextYear > 9999) return date;
  const base = new Date(0);
  base.setUTCFullYear(nextYear, nextMonth - 1, Math.min(day, daysInMonth(nextYear, nextMonth)) + days);
  const shifted = base.getUTCFullYear();
  return shifted < 1 || shifted > 9999 ? date : `${pad(shifted, 4)}-${pad(base.getUTCMonth() + 1)}-${pad(base.getUTCDate())}`;
}

/** 42 ngày của khung lịch tháng, tuần bắt đầu từ thứ Hai. */
export function calendarDays(date: string): string[] {
  const first = `${date.slice(0, 7)}-01`;
  const base = new Date(`${first}T00:00:00Z`);
  const offset = (base.getUTCDay() + 6) % 7;
  return Array.from({ length: 42 }, (_, index) => shiftDate(first, { days: index - offset }));
}

export const vietnamNow = () => new Date(Date.now() + 7 * 3_600_000).toISOString().slice(0, 16);
