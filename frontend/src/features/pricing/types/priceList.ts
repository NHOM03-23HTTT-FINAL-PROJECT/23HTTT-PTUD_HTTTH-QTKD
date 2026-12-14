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

/** SYS-PRC-02 · gửi bảng giá dự thảo và xác nhận của khách hàng (khớp PriceConfirmationService). */
export type ConfirmationState = 'NotSent' | 'Pending' | 'Agreed' | 'Disagreed' | 'NeedsResend';

export type PriceHistoryRow = {
  id: string;
  round: number;
  kind: 'Send' | 'Agreed' | 'Disagreed';
  channel: 'Email' | 'ExportFile' | null;
  version: number;
  at: string;
  by: string;
  recipient: string | null;
  subject: string | null;
  detail: string;
  /** Nội dung gửi/phản hồi thuộc phiên bản cũ của bảng giá (đã bị sửa sau đó). */
  outdated: boolean;
  documentName?: string;
};

export type PriceListFull = {
  priceList: PriceListDetail & { version: number; updatedAt: string; cancellation: { by: string; at: string; reason: string; noticeState: 'Pending' | 'Failed' | 'Sent' | null } | null };
  customerContact: { id?: string | null; name: string | null; email: string | null };
  confirmation: {
    state: ConfirmationState;
    latestSendAt: string | null;
    latestSendChannel: 'Email' | 'ExportFile' | null;
    canSend: boolean;
    canRecord: boolean;
    canSubmit: boolean;
    /** The list goes to approval together with its contract, which is not approved yet. */
    withContract?: boolean;
    canCancel: boolean;
    isOwner: boolean;
  };
  history: PriceHistoryRow[];
  versions?: PriceVersionItem[];
};

export type PriceVersionItem = {
  code: string;
  versionNo: number;
  status: string;
  effectiveFrom: string | null;
  effectiveTo: string | null;
  sourceCode: string | null;
  lines: { serviceId: string; serviceName: string; areaId: string | null; areaName: string | null; unit: string | null; unitPrice: number | null; taxRate: number }[];
};

export type PriceListUpdateResult = { needsResend: boolean; detail: PriceListFull };

export type PriceListCancelResult = { customerNotified: boolean; detail: PriceListFull };

export type SendPriceListInput =
  | { channel: 'Email'; recipient: string; recipientContactId?: string | null; contentVersion?: number; subject: string; body: string }
  | { channel: 'ExportFile'; recipientName: string; format: string; handoverDate: string; handoverToken: string; contentVersion: number };

export type RecordResponseInput = { result: 'Agreed' | 'Disagreed'; responseDate: string; note: string; file: File | null };

export type PriceListSummary = {
  canCancel?: boolean;
  appendixId?: string | null;
  appendixCode?: string | null;
  code: string;
  contractCode: string;
  customerCode: string;
  customerName: string;
  versionNo: number;
  status: string;
  effectiveFrom: string;
  effectiveTo: string;
  lineCount: number;
  createdBy: string;
  createdAt: string;
  confirmation: ConfirmationState;
};

type AppendixPriceLine = { serviceId: string; serviceName: string; areaId: string | null; areaName: string | null; unit: string; unitPrice: number; taxRate: number };

/** Bảng giá lập cùng phụ lục (khớp PriceListService.AppendixOptions). */
export type AppendixPriceOptions = {
  appendix: { code: string; title: string; status: string; effectiveFrom: string; endDate: string };
  contract: { code: string; title: string; customerCode: string; customerName: string };
  sources: { code: string; status: string; versionNo: number; effectiveFrom: string; effectiveTo: string; lines: AppendixPriceLine[] }[];
  additions: { serviceId: string; serviceName: string; areaId: string | null; areaName: string | null; unit: string }[];
  removals: { serviceId: string; areaId: string | null }[];
};
