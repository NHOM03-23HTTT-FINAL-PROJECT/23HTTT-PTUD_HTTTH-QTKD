import type { AppendixFormOptions, AppendixServiceChange, EffectiveContract } from '../types/appendix';

export type AppendixServiceBaseline = EffectiveContract['services'];
type Choice = { value: string; label: string };
export type AppendixServiceChoices = { services: Choice[]; areas: Choice[]; allowNoArea: boolean };
export type AppendixServiceContext = { effectiveFrom: string; applicableUntil: string | null; editingCode?: string };
export function appendixServicePairKey(pair: { serviceCode: string; areaCode: string | null }): string {
  return JSON.stringify([pair.serviceCode, pair.areaCode || null]);
}
function candidatePairs(operation: AppendixServiceChange['operation'], baseline: AppendixServiceBaseline, options: AppendixFormOptions): AppendixServiceBaseline {
  if (operation === 'remove') return baseline;
  return options.services.flatMap(service => [
    ...(!service.requiresArea ? [{ serviceCode: service.serviceCode, serviceName: service.serviceName, areaCode: null, areaName: null, unit: service.unit }] : []),
    ...options.serviceAreas.filter(area => area.serviceCode === service.serviceCode).map(area => ({ serviceCode: service.serviceCode, serviceName: service.serviceName, areaCode: area.areaCode, areaName: area.areaName, unit: service.unit })),
  ]);
}
function reservedPairs(operation: AppendixServiceChange['operation'], options: AppendixFormOptions, context?: AppendixServiceContext): Map<string, string> {
  const occupied = new Map<string, string>();
  if (!context) return occupied;
  const ends = [options.parent.effectiveTo, options.currentEffectiveEndDate, ...options.extensionReservations.map(item => item.newContractEndDate)].sort();
  const fallbackEnd = ends[ends.length - 1];
  const until = context.applicableUntil || fallbackEnd;
  for (const reservation of options.serviceReservations ?? []) {
    if (reservation.code === context.editingCode || ['cancelled', 'rejected', 'expired'].includes(reservation.status.toLowerCase())) continue;
    if (reservation.effectiveFrom > until || (reservation.applicableUntil || fallbackEnd) < context.effectiveFrom) continue;
    for (const row of reservation.serviceChanges) if (row.operation === operation) occupied.set(appendixServicePairKey(row), reservation.code);
  }
  return occupied;
}
/** A service may repeat at another area; only the exact pair is reserved. */
export function getAppendixServiceChoices(index: number, changes: AppendixServiceChange[], baseline: AppendixServiceBaseline, options: AppendixFormOptions, context?: AppendixServiceContext): AppendixServiceChoices {
  const row = changes[index];
  if (!row) return { services: [], areas: [], allowNoArea: false };
  const occupied = new Set(changes.filter((_, i) => i !== index).filter(item => item.serviceCode).map(appendixServicePairKey));
  if (row.operation === 'add') baseline.forEach(item => occupied.add(appendixServicePairKey(item)));
  for (const key of reservedPairs(row.operation, options, context).keys()) occupied.add(key);
  const pairs = candidatePairs(row.operation, baseline, options).filter(item => !occupied.has(appendixServicePairKey(item)));
  const services = [...new Map(pairs.map(item => [item.serviceCode, { value: item.serviceCode, label: item.serviceName }])).values()];
  const servicePairs = pairs.filter(item => item.serviceCode === row.serviceCode);
  const areas = [...new Map(servicePairs.filter(item => item.areaCode !== null).map(item => [item.areaCode!, { value: item.areaCode!, label: `${item.areaCode} · ${item.areaName || item.areaCode}` }])).values()];
  return { services, areas, allowNoArea: servicePairs.some(item => item.areaCode === null) };
}
export function validateAppendixServiceChanges(changes: AppendixServiceChange[], baseline: AppendixServiceBaseline | null, options: AppendixFormOptions, context?: AppendixServiceContext): string | undefined {
  if (baseline === null) return 'Chưa tải được danh sách dịch vụ đang áp dụng. Tải lại trước khi lưu thay đổi dịch vụ.';
  const seen = new Set<string>();
  for (const [index, row] of changes.entries()) {
    const key = appendixServicePairKey(row);
    if (seen.has(key)) return 'Không lặp cặp dịch vụ và khu vực trong các thay đổi.';
    seen.add(key);
    if (!row.serviceCode) return `Chọn dịch vụ cho thay đổi ${index + 1}.`;
    const reservation = reservedPairs(row.operation, options, context).get(key);
    if (reservation) return `Thay đổi ${index + 1}: cặp dịch vụ và khu vực đã được ${reservation} giữ chỗ trong thời gian áp dụng, kể cả khi phụ lục còn Nháp.`;
    if (row.operation === 'remove') {
      if (!baseline.some(item => appendixServicePairKey(item) === key)) return `Thay đổi ${index + 1}: chỉ được loại bỏ dịch vụ và khu vực đang áp dụng trên hợp đồng.`;
    } else {
      if (baseline.some(item => appendixServicePairKey(item) === key)) return `Thay đổi ${index + 1}: cặp dịch vụ và khu vực này đã có trên hợp đồng.`;
      if (!candidatePairs('add', baseline, options).some(item => appendixServicePairKey(item) === key)) return `Thay đổi ${index + 1}: chọn dịch vụ và khu vực được phép bổ sung.`;
    }
  }
  return undefined;
}
export type AppendixServicePreviewRow = AppendixServiceBaseline[number] & { operation: 'unchanged' | 'remove' | 'add' };
export function buildAppendixServicePreview(baseline: AppendixServiceBaseline, changes: AppendixServiceChange[], options: AppendixFormOptions): AppendixServicePreviewRow[] {
  const removed = new Set(changes.filter(row => row.operation === 'remove').map(appendixServicePairKey));
  return [
    ...baseline.map(row => ({ ...row, operation: removed.has(appendixServicePairKey(row)) ? 'remove' as const : 'unchanged' as const })),
    ...changes.filter(row => row.operation === 'add' && row.serviceCode).map(row => {
      const service = options.services.find(item => item.serviceCode === row.serviceCode);
      const area = options.serviceAreas.find(item => item.serviceCode === row.serviceCode && item.areaCode === row.areaCode);
      return { ...row, operation: 'add' as const, serviceName: service?.serviceName || row.serviceCode, unit: service?.unit || '', areaName: area?.areaName || row.areaCode };
    }),
  ];
}
