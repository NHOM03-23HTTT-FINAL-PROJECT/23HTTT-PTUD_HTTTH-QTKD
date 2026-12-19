import { documentRequest } from './documentApi';
import { json } from './contractHttp';

export type ContractAreaItem = { itemId: string; serviceCode: string; serviceName: string; unit: string; estimatedQuantity: number | null; suspendedArea: string | null };
export type ContractAreaDocument = {
  code: string; documentType: 'contract' | 'appendix'; parentCode: string | null; title: string; customerName: string;
  effectiveFrom: string; effectiveTo: string; ownerName: string; updatedAt: string; version: number; services: ContractAreaItem[];
};
export type ContractAreaQueue = { items: ContractAreaDocument[]; areas: { serviceCode: string; areaCode: string; areaName: string }[] };

export const contractAreasApi = {
  pending: (signal?: AbortSignal) => documentRequest<ContractAreaQueue>('/contract-areas', { signal }),
  assign: (code: string, baseVersion: number, assignments: { itemId: string; areaCode: string }[]) =>
    documentRequest<void>(`/contract-areas/${encodeURIComponent(code)}`, { method: 'PUT', body: json({ baseVersion, assignments }) }),
};
