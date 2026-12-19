import { EMAIL_MAX_LENGTH, EMAIL_MESSAGE, PHONE_MAX_LENGTH, PHONE_MESSAGE, TAX_CODE_MESSAGE, isEmail, isPhone, normalizeTaxCode } from '@/utils/contactRules';
import type { CustomerDraft, CustomerFieldErrors } from '../types/customer';

/** Giới hạn độ dài của backend. */
export const CUSTOMER_MAX_LENGTH = {
  name: 250,
  taxCode: 14,
  address: 5000,
  representative: 200,
  contactName: 200,
  contactTitle: 150,
  phone: PHONE_MAX_LENGTH,
  email: EMAIL_MAX_LENGTH,
} as const;

export const MISSING_CONTACT_MESSAGE = 'Nhập điện thoại hoặc email (ít nhất một).';

export const EMPTY_CUSTOMER_DRAFT: CustomerDraft = {
  name: '',
  taxCode: '',
  address: '',
  representative: '',
  contactName: '',
  contactTitle: '',
  phone: '',
  email: '',
  customerGroup: '',
  serviceGroups: [],
};

/** Bỏ khoảng trắng thừa trước khi kiểm tra và lưu; trường chỉ có khoảng trắng coi như bỏ trống (A5.1). */
export function normalizeCustomerDraft(draft: CustomerDraft): CustomerDraft {
  return {
    ...draft,
    name: draft.name.trim(),
    taxCode: draft.taxCode.trim(),
    address: draft.address.trim(),
    representative: draft.representative.trim(),
    contactName: draft.contactName.trim(),
    contactTitle: draft.contactTitle.trim(),
    phone: draft.phone.trim(),
    email: draft.email.trim(),
  };
}

/**
 * Quy tắc nhập liệu của UC-CUS-01 (frame 01.2 / 01.3). Dùng chung cho FE và server giả lập;
 * BE thật vẫn phải tự kiểm tra lại.
 */
export function validateCustomerDraft(input: CustomerDraft, hasPersonChannel = false): CustomerFieldErrors {
  const draft = normalizeCustomerDraft(input);
  const errors: CustomerFieldErrors = {};

  if (!draft.name) errors.name = 'Vui lòng nhập tên khách hàng (không chỉ gồm khoảng trắng).';

  if (!draft.taxCode) errors.taxCode = 'Vui lòng nhập mã số thuế.';
  else if (!normalizeTaxCode(draft.taxCode)) errors.taxCode = TAX_CODE_MESSAGE;

  if (!draft.address) errors.address = 'Vui lòng nhập địa chỉ.';
  if (!draft.representative) errors.representative = 'Vui lòng nhập người đại diện.';

  // A5.5: cần ít nhất một phương thức liên hệ.
  if (!draft.phone && !draft.email && !hasPersonChannel) {
    errors.phone = MISSING_CONTACT_MESSAGE;
    errors.email = MISSING_CONTACT_MESSAGE;
  }
  if (draft.phone && !isPhone(draft.phone)) errors.phone = PHONE_MESSAGE;
  if (draft.email && !isEmail(draft.email)) errors.email = EMAIL_MESSAGE;

  return errors;
}

/** Các ô đã có nội dung; dùng khi khôi phục bản nháp để báo lỗi dữ liệu đã nhập từ lần trước. */
export const filledFields = <T extends object>(values: T) =>
  (Object.keys(values) as (keyof T & string)[]).filter((field) => typeof values[field] === 'string' && (values[field] as string).trim() !== '');

/** Chỉ giữ lỗi của các ô đã rời; thiếu cả điện thoại lẫn email chỉ báo khi đã rời cả hai ô. */
export function touchedErrors(errors: CustomerFieldErrors, touched: ReadonlySet<string>): CustomerFieldErrors {
  const leftBoth = touched.has('phone') && touched.has('email');
  return Object.fromEntries(Object.entries(errors).filter(([field, message]) =>
    touched.has(field) && (message !== MISSING_CONTACT_MESSAGE || leftBoth)));
}

/** Lỗi duy nhất là thiếu cả điện thoại và email → banner riêng của frame 01.3. */
export function isOnlyMissingContact(errors: CustomerFieldErrors): boolean {
  const keys = Object.keys(errors);
  return keys.length === 2 && errors.phone === MISSING_CONTACT_MESSAGE && errors.email === MISSING_CONTACT_MESSAGE;
}

export function isDraftEmpty(draft: CustomerDraft): boolean {
  return Object.entries(draft).every(([, value]) => (Array.isArray(value) ? value.length === 0 : !value.trim()));
}
