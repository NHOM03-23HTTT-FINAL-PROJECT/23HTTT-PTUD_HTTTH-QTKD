/** SYS-PRC-01 · dữ liệu bảng giá dự thảo (khớp PriceListService ở backend). */

export type PriceContractItem = {
  itemId: string;
  serviceId: string;
  serviceCode: string;
  serviceName: string;
  defaultUnit: string;
  requiresArea: boolean;
  areaId: string | null;
  areaCode: string | null;
  areaName: string | null;
  areaActive: boolean;
};

export type ExistingPriceList = {
  code: string;
  status: string;
  versionNo: number;
  effectiveFrom: string;
  effectiveTo: string;
  lineCount: number;
};

export type PriceListOptions = {
  contract: { code: string; title: string; customerCode: string; customerName: string; status: string; startDate: string; endDate: string };
  units: string[];
  items: PriceContractItem[];
  existingPriceLists: ExistingPriceList[];
};

/** Một dòng giá đang nhập; số giữ dạng chuỗi để báo lỗi đúng dữ liệu gốc. */
export type PriceLineDraft = { key: string; serviceId: string; areaId: string; unit: string; unitPrice: string; taxRate: string };

export type PriceListDraft = { effectiveFrom: string; effectiveTo: string; lines: PriceLineDraft[] };

export type PriceListDetail = {
  id: string;
  code: string;
  contractCode: string;
  contractTitle: string;
  contractStart: string;
  contractEnd: string;
  customerCode: string;
  customerName: string;
  versionNo: number;
  status: string;
  effectiveFrom: string;
  effectiveTo: string;
  createdBy: string;
  createdAt: string;
  lines: { serviceId: string; serviceName: string; areaId: string | null; areaName: string | null; unit: string; unitPrice: number; taxRate: number }[];
};
