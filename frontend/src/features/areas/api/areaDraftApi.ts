import type { AreaDraft, AreaTypeCode } from '../types/area';
import { parseAreaNumber } from '../utils/areaValidation';

/** Giá trị bản nháp của biểu mẫu khu vực; trường sai định dạng được lưu thành trống. */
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

/** Các giá trị đã nhập của bản nháp không còn áp được, để người dùng sao chép. */
export function areaDraftSummary(values: AreaDraftValues): string {
  return [values.areaName, values.areaType, values.coordinates, values.technicalDescription].filter(Boolean).join(' · ') || 'không có';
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
