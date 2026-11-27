const vn = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 2 });

/** Chỉ giữ chữ số: giá trị lưu trong form là số nguyên đồng, không dấu phân cách. */
export const digitsOnly = (value: string): string => value.replace(/\D/g, '').replace(/^0+(?=\d)/, '');

/** "34000000" → "34.000.000". */
export const groupDigits = (digits: string): string => (digits ? vn.format(Number(digits)) : '');

/** Đọc số tiền thành chữ để người nhập biết đúng cấp độ: "34 triệu đồng", "1,5 tỷ đồng". */
export function moneyWords(digits: string): string {
  const n = Number(digits);
  if (!digits || !Number.isFinite(n) || n <= 0) return '';
  if (n >= 1e9) return `${vn.format(n / 1e9)} tỷ đồng`;
  if (n >= 1e6) return `${vn.format(n / 1e6)} triệu đồng`;
  if (n >= 1e3) return `${vn.format(n / 1e3)} nghìn đồng`;
  return `${vn.format(n)} đồng`;
}
