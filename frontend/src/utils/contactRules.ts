export const EMAIL_MAX_LENGTH = 254;
export const PHONE_MAX_LENGTH = 30;

/** Giữ khớp với EmailRules.cs ở backend. */
const EMAIL = /^[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+(?:\.[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+)*@(?:[A-Za-z0-9](?:[A-Za-z0-9-]*[A-Za-z0-9])?\.)+[A-Za-z][A-Za-z0-9-]*[A-Za-z0-9]$/;

export const EMAIL_MESSAGE = 'Email không đúng định dạng. Ví dụ: lienhe@congty.vn.';
export const PHONE_MESSAGE = 'Điện thoại chỉ gồm chữ số; dấu + chỉ đặt ở đầu.';
export const TAX_CODE_MESSAGE = 'Mã số thuế phải gồm 10 hoặc 13 chữ số.';

export const isEmail = (value: string) => value.length <= EMAIL_MAX_LENGTH && EMAIL.test(value);

/** Chỉ gồm chữ số, dấu + (nếu có) chỉ ở đầu. */
export const isPhone = (value: string) => value.length <= PHONE_MAX_LENGTH && /^\+?\d+$/.test(value);

/** Bỏ dấu gạch trước 3 số cuối của mã 13 số; trả null khi sai định dạng. */
export function normalizeTaxCode(value: string): string | null {
  const input = value.trim();
  return /^\d{10}(?:-?\d{3})?$/.test(input) ? input.replace('-', '') : null;
}
