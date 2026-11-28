export function formatPeriod(period: string) {
  const [year, month] = period.split('-');
  return `${month}/${year}`;
}

const dateTime = new Intl.DateTimeFormat('vi-VN', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit', hour12: false, timeZone: 'Asia/Ho_Chi_Minh' });
const number = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 4 });
export const outputDate = (value?: string | null) => {
  if (!value) return '—';
  const parts = Object.fromEntries(dateTime.formatToParts(new Date(value)).map(part => [part.type, part.value]));
  return `${parts.day}/${parts.month}/${parts.year} ${parts.hour}:${parts.minute}`;
};
export const outputQuantity = (value: number, unit: string | null) => `${number.format(value)}${unit ? ` ${unit}` : ''}`;
