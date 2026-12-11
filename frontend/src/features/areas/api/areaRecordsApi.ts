import { ApiError, apiRequest } from '@/lib/http/client';
import {
  AreaRecordsError,
  type AreaContractList,
  type AreaContractQuery,
  type AreaPriceList,
  type AreaRecordData,
  type AreaRecordGroup,
  type AreaService,
  type AreaStaff,
} from '../types/area';
import type { AreaPriceListServerDto, AreaServerDto } from './areaDto';

/** Giá trị mặc định khi BE chưa trả nhóm dịch vụ / ngày bắt đầu / điện thoại của dòng liên kết. */
const DEFAULT_SERVICE_GROUP = 'Dịch vụ cảng';
const DEFAULT_SINCE = '2026-01-01';
const DEFAULT_PHONE = '0903 000 111';

const path = (areaId: string) => `/areas/${encodeURIComponent(areaId)}`;

async function services(areaId: string): Promise<AreaService[]> {
  const area = await apiRequest<AreaServerDto>(path(areaId));
  return (area.services ?? []).map((s) => ({
    name: s.serviceName,
    group: DEFAULT_SERVICE_GROUP,
    unit: s.unit || 'Lô',
    since: DEFAULT_SINCE,
  }));
}

async function staff(areaId: string): Promise<AreaStaff[]> {
  const area = await apiRequest<AreaServerDto>(path(areaId));
  return (area.assignments ?? [])
    .filter((a) => !a.toDate || new Date(a.toDate) > new Date())
    .map((a) => ({
      name: a.staffName || a.username || 'Cán bộ khai thác',
      staffCode: a.username || 'NV-KT',
      since: a.fromDate ? String(a.fromDate).slice(0, 10) : DEFAULT_SINCE,
      phone: DEFAULT_PHONE,
    }));
}

async function priceLists(areaId: string): Promise<AreaPriceList[]> {
  const rows = await apiRequest<AreaPriceListServerDto[]>(`${path(areaId)}/price-lists`);
  return (Array.isArray(rows) ? rows : []).map((p) => ({
    code: p.code,
    customer: p.customer,
    contract: p.contract,
    services: p.services,
    unitPrice: p.unitPrice,
    unit: p.unit,
    from: p.from,
    to: p.to,
    status: p.status as AreaPriceList['status'],
  }));
}

/** null khi người dùng không có quyền xem hợp đồng. */
export async function fetchAreaContracts(areaId: string, query: Partial<AreaContractQuery>): Promise<AreaContractList | null> {
  const params = new URLSearchParams();
  Object.entries(query).forEach(([key, value]) => value && params.set(key, String(value)));
  try {
    return await apiRequest<AreaContractList>(`${path(areaId)}/contracts?${params}`);
  } catch (error) {
    if (error instanceof ApiError && error.status === 403) return null;
    throw error;
  }
}

/** Gộp mọi trang, cho số trên tab, file lý lịch và danh sách loại hợp đồng để lọc. */
export async function fetchAllAreaContracts(areaId: string, includeChildren = false): Promise<AreaContractList | null> {
  const result = await fetchAreaContracts(areaId, { includeChildren, size: 20 });
  for (let page = 2; result && result.items.length < result.total; page++) {
    const next = await fetchAreaContracts(areaId, { includeChildren, size: 20, page });
    if (!next?.items.length) break;
    result.items.push(...next.items);
  }
  return result;
}

/** UC-ARE-13: một nhóm thông tin liên kết của khu vực; lỗi tải trả nhóm rỗng để các nhóm khác vẫn hiển thị. */
export async function loadAreaRecords<G extends AreaRecordGroup>(areaId: string, group: G): Promise<AreaRecordData[G]> {
  const empty: AreaRecordData = { services: [], staff: [], priceLists: [], contracts: null };
  const loaders: { [K in AreaRecordGroup]: () => Promise<AreaRecordData[K]> } = {
    services: () => services(areaId),
    staff: () => staff(areaId),
    priceLists: () => priceLists(areaId),
    contracts: () => fetchAllAreaContracts(areaId),
  };
  const load = loaders[group] as (() => Promise<AreaRecordData[G]>) | undefined;
  if (!load) throw new AreaRecordsError(group);
  try {
    return await load();
  } catch {
    // Bảng giá, hợp đồng không được hiện "chưa có dữ liệu" khi thật ra tải lỗi.
    if (group === 'priceLists' || group === 'contracts') throw new AreaRecordsError(group);
    return empty[group];
  }
}
