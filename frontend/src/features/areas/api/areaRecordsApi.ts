import { apiRequest } from '@/lib/http/client';
import {
  AreaRecordsError,
  type AreaContract,
  type AreaPriceList,
  type AreaRecordData,
  type AreaRecordGroup,
  type AreaService,
  type AreaStaff,
} from '../types/area';
import type { AreaContractsServerDto, AreaPriceListServerDto, AreaServerDto } from './areaDto';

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

async function contracts(areaId: string): Promise<AreaRecordData['contracts']> {
  const res = await apiRequest<AreaContractsServerDto>(`${path(areaId)}/contracts`);
  return {
    items: (res?.items ?? []).map((c) => ({
      code: c.code,
      customer: c.customer,
      from: c.from,
      to: c.to,
      volume: Number(c.volume || 0),
      volumeUnit: (c.volumeUnit || 'container') as AreaContract['volumeUnit'],
    })),
    output: res?.output
      ? {
          period: res.output.period || '10/2026',
          lifts: Number(res.output.lifts || 0),
          storageTeuDays: Number(res.output.storageTeuDays || 0),
          periods: Number(res.output.periods || 1),
        }
      : null,
  };
}

/** UC-ARE-13: một nhóm thông tin liên kết của khu vực; lỗi tải trả nhóm rỗng để các nhóm khác vẫn hiển thị. */
export async function loadAreaRecords<G extends AreaRecordGroup>(areaId: string, group: G): Promise<AreaRecordData[G]> {
  const empty: AreaRecordData = { services: [], staff: [], priceLists: [], contracts: { items: [], output: null } };
  const loaders: { [K in AreaRecordGroup]: () => Promise<AreaRecordData[K]> } = {
    services: () => services(areaId),
    staff: () => staff(areaId),
    priceLists: () => priceLists(areaId),
    contracts: () => contracts(areaId),
  };
  const load = loaders[group] as (() => Promise<AreaRecordData[G]>) | undefined;
  if (!load) throw new AreaRecordsError(group);
  try {
    return await load();
  } catch {
    // Bảng giá không được hiện "chưa có dữ liệu" khi thật ra tải lỗi.
    if (group === 'priceLists') throw new AreaRecordsError(group);
    return empty[group];
  }
}
