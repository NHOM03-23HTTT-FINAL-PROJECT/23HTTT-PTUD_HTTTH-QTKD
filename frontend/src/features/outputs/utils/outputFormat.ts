export function formatPeriod(period: string) {
  const [year, month] = period.split('-');
  return `${month}/${year}`;
}

const dateTime = new Intl.DateTimeFormat('vi-VN', { dateStyle: 'short', timeStyle: 'short', timeZone: 'Asia/Ho_Chi_Minh' });
const number = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 4 });
export const outputDate = (value?: string | null) => value ? dateTime.format(new Date(value)) : '—';
export const outputQuantity = (value: number, unit: string | null) => `${number.format(value)}${unit ? ` ${unit}` : ''}`;
