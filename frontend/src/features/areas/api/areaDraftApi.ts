import { apiRequest } from '@/lib/http/client';
import type { AreaDraft, AreaTypeCode } from '../types/area';
import { parseAreaNumber } from '../utils/areaValidation';

/** Giá trị bản nháp như máy chủ lưu; trường sai định dạng được lưu thành trống. */
export type AreaDraftValues = {
  areaCode: string | null;
  areaName: string | null;
  areaType: string | null;
  parentCode: string | null;
  coordinates: string | null;
  address: string | null;
  areaM2: number | null;
  capacity: number | null;
  technicalDescription: string | null;
};

export type StoredAreaDraft = {
  version: number;
  savedAt: string;
  values: AreaDraftValues;
  /** Bản nháp chỉnh sửa: phiên bản khu vực lúc bắt đầu sửa; stale khi khu vực đã đổi sau đó. */
  baseVersion?: number | null;
  stale?: boolean;
};

export type SaveDraftInput = { version: number | null; force?: boolean; baseVersion?: number; values: AreaDraftValues };
export type SavedDraft = { version: number; savedAt: string | null };

/** code = null: bản nháp tạo mới; ngược lại là bản nháp chỉnh sửa khu vực đó. */
const path = (code: string | null) => (code ? `/areas/${encodeURIComponent(code)}/draft` : '/areas/draft');

export const areaDraftApi = {
  get: async (code: string | null) => (await apiRequest<{ draft: StoredAreaDraft | null }>(path(code))).draft,
  save: (code: string | null, input: SaveDraftInput, keepalive = false) =>
    apiRequest<SavedDraft>(path(code), { method: 'PUT', keepalive, body: JSON.stringify(input) }),
  discard: (code: string | null) => apiRequest<void>(path(code), { method: 'DELETE' }),
};

const text = (value: string) => (value.trim() === '' ? null : value);

export function toDraftValues(draft: AreaDraft, address: string): AreaDraftValues {
  return {
    areaCode: text(draft.code),
    areaName: text(draft.name),
    areaType: text(draft.type),
    parentCode: text(draft.parentCode),
    coordinates: text(draft.gps),
    address: text(address),
    areaM2: draft.areaSize ? parseAreaNumber(draft.areaSize) : null,
    capacity: draft.capacity ? parseAreaNumber(draft.capacity) : null,
    technicalDescription: text(draft.standards),
  };
}

const number = (value: number | null) => (value === null ? '' : value.toLocaleString('vi-VN'));

export function fromDraftValues(values: AreaDraftValues, base: AreaDraft): AreaDraft {
  return {
    ...base,
    code: values.areaCode ?? '',
    name: values.areaName ?? '',
    type: (values.areaType ?? '') as AreaTypeCode | '',
    parentCode: values.parentCode ?? '',
    gps: values.coordinates ?? '',
    areaSize: number(values.areaM2),
    capacity: number(values.capacity),
    standards: values.technicalDescription ?? '',
  };
}
