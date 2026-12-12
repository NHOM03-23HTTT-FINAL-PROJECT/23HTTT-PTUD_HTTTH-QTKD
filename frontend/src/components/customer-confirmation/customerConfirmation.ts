import { ApiError } from '@/features/contracts/api/contractHttp';

export type ConfirmationChannel = 'Email' | 'ExportFile';

export type ErrorView = { message: string; fields: Record<string, string>; restartHandover?: boolean };

export const CHANNEL_LABEL: Record<ConfirmationChannel, string> = { Email: 'Email', ExportFile: 'Trao trực tiếp' };

export type ConfirmationHistoryRow = {
  id: string;
  round: number;
  kind: 'Send' | 'Agreed' | 'Disagreed';
  channel: ConfirmationChannel | null;
  at: string;
  by: string;
  detail: string | null;
  /** Gửi/phản hồi này thuộc nội dung đã bị chỉnh sửa hoặc đối soát lại sau đó. */
  outdated: boolean;
  documentName?: string | null;
};

/** Lỗi theo trường từ `fieldErrors` hoặc từ cặp `field` + `message`. */
export function fieldErrorsOf(error: unknown): Record<string, string> {
  if (!(error instanceof ApiError)) return {};
  const { fieldErrors, field, message } = error.details;
  if (fieldErrors && typeof fieldErrors === 'object')
    return Object.fromEntries(Object.entries(fieldErrors as Record<string, unknown>).filter((e): e is [string, string] => typeof e[1] === 'string'));
  return typeof field === 'string' && typeof message === 'string' ? { [field]: message } : {};
}

export const ACCEPTED_DOCUMENTS = '.pdf,.doc,.docx,.xls,.xlsx,.jpg,.jpeg,.png,.eml,.msg';
