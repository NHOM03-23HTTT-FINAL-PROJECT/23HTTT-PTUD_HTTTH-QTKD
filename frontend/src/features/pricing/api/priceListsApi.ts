import { documentRequest } from '@/features/contracts/api/documentApi';
import { json } from '@/features/contracts/api/contractHttp';
import type { PriceListDetail, PriceListDraft, PriceListOptions } from '../types/priceList';

export const priceListsApi = {
  options: (contractCode: string, signal?: AbortSignal) =>
    documentRequest<PriceListOptions>(`/contracts/${encodeURIComponent(contractCode)}/price-list-options`, { signal }),

  async create(contractCode: string, draft: PriceListDraft): Promise<PriceListDetail> {
    const lines = draft.lines.map((line) => ({
      serviceId: line.serviceId || '00000000-0000-0000-0000-000000000000',
      areaId: line.areaId || null,
      unit: line.unit,
      unitPrice: Number(line.unitPrice) || 0,
      taxRate: Number(line.taxRate) || 0,
    }));
    const result = await documentRequest<{ priceList: PriceListDetail }>(`/contracts/${encodeURIComponent(contractCode)}/price-lists`, {
      method: 'POST',
      body: json({ effectiveFrom: draft.effectiveFrom, effectiveTo: draft.effectiveTo, lines }),
    });
    return result.priceList;
  },

  async get(code: string, signal?: AbortSignal): Promise<PriceListDetail> {
    return (await documentRequest<{ priceList: PriceListDetail }>(`/price-lists/${encodeURIComponent(code)}`, { signal })).priceList;
  },
};
