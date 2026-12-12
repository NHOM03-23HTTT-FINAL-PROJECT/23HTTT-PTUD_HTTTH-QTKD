import type { AppendixDraft, AppendixFormOptions } from '../types/appendix';

export const EMPTY_APPENDIX_DRAFT: AppendixDraft = {
  title: '', adjustmentTypes: [], effectiveFrom: '', applicableUntil: null, reason: '',
  extensionBaseEndDate: null, newContractEndDate: null, serviceChanges: [],
  termsBefore: null, termsAfter: null, otherName: null, otherBefore: null, otherAfter: null,
};
export type AppendixErrors = Partial<Record<keyof AppendixDraft, string>>;
/** CheckExtension only accepts the endpoint of the continuous reservation chain. */
export function appendixExtensionBase(options: AppendixFormOptions, editingCode?: string): { value: string; reservationCode: string | null } {
  let value = options.currentEffectiveEndDate;
  let reservationCode: string | null = null;
  const reservations = options.extensionReservations
    .filter(item => item.code !== editingCode && !['cancelled', 'rejected', 'expired'].includes(item.status.toLowerCase()) && item.newContractEndDate > item.originalEndDate)
    .sort((left, right) => left.originalEndDate.localeCompare(right.originalEndDate));
  for (const reservation of reservations) {
    if (reservation.originalEndDate === value) { value = reservation.newContractEndDate; reservationCode = reservation.code; }
  }
  return { value, reservationCode };
}
/** Hidden inputs remain in the editor so changing selection never loses unsaved work. */
export function normalizeAppendixDraft(draft: AppendixDraft): AppendixDraft {
  const has = (type: AppendixDraft['adjustmentTypes'][number]) => draft.adjustmentTypes.includes(type);
  return { ...draft, applicableUntil: draft.applicableUntil || null,
    extensionBaseEndDate: has('extension') ? draft.extensionBaseEndDate : null,
    newContractEndDate: has('extension') ? draft.newContractEndDate : null,
    serviceChanges: has('services') ? draft.serviceChanges : [],
    termsBefore: has('terms') ? draft.termsBefore : null, termsAfter: has('terms') ? draft.termsAfter : null,
    otherName: has('other') ? draft.otherName : null, otherBefore: has('other') ? draft.otherBefore : null,
    otherAfter: has('other') ? draft.otherAfter : null,
  };
}
export function isAppendixDate(value: string | null): boolean {
  return !!value && /^\d{4}-\d{2}-\d{2}$/.test(value) && !Number.isNaN(Date.parse(value)) && new Date(value).toISOString().slice(0, 10) === value;
}
export function validateAppendixDraft(input: AppendixDraft): AppendixErrors {
  const draft = normalizeAppendixDraft(input);
  const errors: AppendixErrors = {};
  const required = (field: keyof AppendixDraft, max: number) => {
    const value = draft[field];
    if (typeof value !== 'string' || !value.trim()) errors[field] = 'Vui lòng nhập nội dung này.';
    else if (value.trim().length > max) errors[field] = `Tối đa ${max.toLocaleString('vi-VN')} ký tự.`;
  };
  required('title', 500); required('reason', 4000);
  if (!draft.adjustmentTypes.length || draft.adjustmentTypes.length > 4 || new Set(draft.adjustmentTypes).size !== draft.adjustmentTypes.length || draft.adjustmentTypes.some(type => !['extension', 'services', 'terms', 'other'].includes(type))) errors.adjustmentTypes = 'Chọn ít nhất một loại điều chỉnh hợp lệ.';
  if (!isAppendixDate(draft.effectiveFrom)) errors.effectiveFrom = 'Nhập ngày bắt đầu hiệu lực hợp lệ.';
  if (draft.applicableUntil && (!isAppendixDate(draft.applicableUntil) || draft.applicableUntil < draft.effectiveFrom)) errors.applicableUntil = 'Ngày kết thúc áp dụng phải từ ngày hiệu lực trở đi.';
  if (draft.adjustmentTypes.includes('extension')) {
    if (!isAppendixDate(draft.extensionBaseEndDate)) errors.extensionBaseEndDate = 'Chọn mốc kết thúc hiện hành cần gia hạn.';
    if (!isAppendixDate(draft.newContractEndDate)) errors.newContractEndDate = 'Nhập ngày kết thúc hợp đồng mới.';
    else if (isAppendixDate(draft.extensionBaseEndDate) && draft.newContractEndDate! <= draft.extensionBaseEndDate!) errors.newContractEndDate = 'Ngày kết thúc mới phải sau mốc cần gia hạn.';
  }
  if (draft.adjustmentTypes.includes('services')) {
    const changes = draft.serviceChanges;
    if (!changes.length || changes.length > 500 || changes.some(c => !c.serviceCode.trim() || c.serviceCode.length > 80 || (c.areaCode?.length ?? 0) > 80 || !['add', 'remove'].includes(c.operation))) errors.serviceChanges = 'Nhập các thay đổi dịch vụ/khu vực hợp lệ.';
    else if (new Set(changes.map(c => JSON.stringify([c.serviceCode, c.areaCode || '']))).size !== changes.length) errors.serviceChanges = 'Không lặp cặp dịch vụ và khu vực.';
  }
  const optionalBefore = (field: 'termsBefore' | 'otherBefore') => {
    if ((draft[field]?.length ?? 0) > 100000) errors[field] = 'Nội dung không được vượt quá 100.000 ký tự.';
  };
  if (draft.adjustmentTypes.includes('terms')) { optionalBefore('termsBefore'); required('termsAfter', 100000); }
  if (draft.adjustmentTypes.includes('other')) { required('otherName', 500); optionalBefore('otherBefore'); required('otherAfter', 100000); }
  return errors;
}
