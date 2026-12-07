import type { ApiError } from '@/lib/http/client';
import type {
  Area,
  AreaHistoryEntry,
  AreaHistoryKind,
  AreaLevel,
  AreaListItem,
  AreaRef,
  AreaReferences,
  AreaStatus,
  AreaTypeCode,
  ParentRejection,
} from '../types/area';

/*
 * Hình dạng JSON mà Backend trả về (QTKD.Application/Features/Areas/Dtos/AreaDtos.cs, camelCase,
 * enum dạng chuỗi) và các hàm chuyển sang kiểu của UI. Chỉ nơi này biết tên trường của API.
 */

export type AreaHistoryServerDto = {
  kind: string;
  action: string;
  by: string;
  byTitle: string;
  at: string;
  version: number;
  detail: string;
  reason?: string | null;
};

export type AreaServiceServerDto = { serviceId: string; serviceName: string; unit: string; isMandatory: boolean };

export type AreaAssignmentServerDto = {
  assignmentId: string;
  userId: string;
  staffName: string;
  username: string;
  fromDate: string;
  toDate?: string | null;
};

export type AreaServerDto = {
  areaId: string;
  areaCode: string;
  areaName: string;
  areaType: string;
  parentAreaId?: string | null;
  parentAreaName?: string | null;
  parentAreaCode?: string | null;
  level: number;
  hierarchyPath: string;
  coordinates?: string | null;
  areaM2: number;
  capacity: number;
  technicalDescription?: string | null;
  status: 'Active' | 'Suspended';
  rowVersion: number;
  createdAt?: string | null;
  createdBy?: string | null;
  createdByTitle?: string | null;
  services?: AreaServiceServerDto[];
  assignments?: AreaAssignmentServerDto[];
  history?: AreaHistoryServerDto[];
  /** Chỉ có ở các nút của cây khu vực. */
  children?: unknown[];
};

export type AreaPageServerDto = {
  items: AreaServerDto[];
  totalCount: number;
  pageNumber: number;
  pageSize: number;
  totalPages: number;
};

export type AreaPriceListServerDto = {
  code: string;
  customer: string;
  contract: string;
  services: string;
  unitPrice: number;
  unit: string;
  from: string;
  to: string;
  status: string;
};

export type AreaContractItemServerDto = {
  code: string;
  customer: string;
  from: string;
  to: string;
  volume: number;
  volumeUnit: string;
};

export type AreaContractsServerDto = {
  items?: AreaContractItemServerDto[];
  output?: { period: string; lifts: number; storageTeuDays: number; periods?: number } | null;
};

export type OperationCatalogsServerDto = {
  services: Array<{ serviceId: string; name: string; group: string; unit: string }>;
  staff: Array<{ userId: string; name: string; staffCode: string; phone: string; defaultTitle: string }>;
};

/** Phần chi tiết đi kèm mã lỗi nghiệp vụ (409/400) của các thao tác ghi. */
export type AreaErrorDetail = {
  existing?: AreaRef;
  parent?: AreaRef | null;
  reason?: ParentRejection;
  references?: AreaReferences;
  latest?: AreaServerDto;
  updatedBy?: string;
  updatedAt?: string;
};

/** Điểm duy nhất ép kiểu phần chi tiết lỗi của API. */
export function areaErrorDetail(error: ApiError): AreaErrorDetail {
  return error.detail as AreaErrorDetail;
}

/** Mã khu vực cha: ưu tiên mã BE trả, nếu không thì lấy phần tử áp chót của đường dẫn phân cấp. */
export function parentCodeOf(dto: Pick<AreaServerDto, 'parentAreaCode' | 'hierarchyPath'>): string | null {
  if (dto.parentAreaCode) return dto.parentAreaCode;
  const parts = dto.hierarchyPath?.split('/').filter(Boolean) ?? [];
  return parts.length > 1 ? parts[parts.length - 2] : null;
}

function statusOf(dto: Pick<AreaServerDto, 'status'>): AreaStatus {
  return String(dto.status).toLowerCase() === 'active' ? 'active' : 'suspended';
}

/** Chuyển AreaDto từ Backend API thành Area của UI. */
export function mapDtoToArea(dto: AreaServerDto): Area {
  const history: AreaHistoryEntry[] = (dto.history ?? []).map((h) => ({
    kind: (h.kind || 'update') as AreaHistoryKind,
    action: h.action || 'Thao tác hồ sơ',
    by: h.by || 'Hệ thống',
    byTitle: h.byTitle ?? '',
    at: h.at || new Date().toISOString(),
    version: Number(h.version || 1),
    detail: h.detail || '',
    reason: h.reason || undefined,
  }));

  return {
    id: dto.areaId,
    code: dto.areaCode,
    name: dto.areaName,
    type: dto.areaType as AreaTypeCode,
    parentCode: parentCodeOf(dto),
    level: (dto.level || 1) as AreaLevel,
    path: dto.hierarchyPath || `/${dto.areaCode}`,
    gps: dto.coordinates || '',
    areaSize: dto.areaM2 != null ? Number(dto.areaM2) : null,
    capacity: dto.capacity != null ? Number(dto.capacity) : null,
    capacityUnit: 'TEU',
    standards: dto.technicalDescription || '',
    status: statusOf(dto),
    version: dto.rowVersion != null ? dto.rowVersion : 1,
    // Rỗng khi BE không có nhật ký tạo (dữ liệu nạp sẵn): không tự điền thời điểm hay người tạo.
    createdAt: dto.createdAt || '',
    createdBy: dto.createdBy || '',
    createdByTitle: dto.createdByTitle || '',
    history,
  };
}

/** Chuyển AreaDto thành AreaListItem để hiển thị trên bảng tra cứu. */
export function mapDtoToListItem(dto: AreaServerDto): AreaListItem {
  return {
    code: dto.areaCode,
    name: dto.areaName,
    type: dto.areaType as AreaTypeCode,
    parentCode: parentCodeOf(dto),
    level: (dto.level || 1) as AreaLevel,
    areaSize: dto.areaM2 != null ? Number(dto.areaM2) : null,
    capacity: dto.capacity != null ? Number(dto.capacity) : null,
    capacityUnit: 'TEU',
    status: statusOf(dto),
    childCount: dto.children ? dto.children.length : 0,
  };
}

/* ---------- Số liệu Bảng điều khiển (GET /areas/dashboard) ---------- */

export interface AreaDashboardArea {
  areaCode: string;
  areaName: string;
  areaType: string;
  parentAreaCode?: string | null;
  parentAreaName?: string | null;
  level: number;
  hierarchyPath: string;
  areaM2: number;
  capacity: number;
  technicalDescription?: string | null;
  status: number | string;
}

export interface AreaDashboardNode extends AreaDashboardArea {
  children: AreaDashboardNode[];
}

export interface SuspendedAreaDashboardDto {
  area: AreaDashboardArea;
  reason?: string | null;
  changedBy?: string | null;
  changedAt?: string | null;
}

export interface AreaDashboardDto {
  totalAreas: number;
  activeCount: number;
  suspendedCount: number;
  level1Count: number;
  level1Names: string[];
  level2Count: number;
  level3Count: number;
  incompleteCount: number;
  incompleteAreas: AreaDashboardArea[];
  unassignedAreas: AreaDashboardArea[];
  suspendedAreas: SuspendedAreaDashboardDto[];
  recentAreas: AreaDashboardArea[];
  areaTree: AreaDashboardNode[];
}
