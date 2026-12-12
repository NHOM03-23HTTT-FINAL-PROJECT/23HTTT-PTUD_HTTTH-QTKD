import { RecordCustomerResponseDialog } from '@/components/customer-confirmation/RecordCustomerResponseDialog';
import { CHANNEL_LABEL } from '@/components/customer-confirmation/customerConfirmation';
import { priceListsApi } from '../api/priceListsApi';
import type { PriceListFull } from '../types/priceList';
import { priceListErrorMessage, priceListFieldErrors } from '../utils/priceListPresentation';

type Props = { data: PriceListFull; onClose: () => void; onSaved: (data: PriceListFull, result: 'Agreed' | 'Disagreed') => void };

/** Frame 02.5 / 02.6 / 02.8 · ghi nhận phản hồi của khách hàng, bắt buộc đính kèm tài liệu xác nhận. */
export function RecordResponseDialog({ data, onClose, onSaved }: Props) {
  const p = data.priceList;
  const send = [...data.history].reverse().find((h) => h.kind === 'Send' && h.version === p.version);
  return (
    <RecordCustomerResponseDialog width={820}
      hint="Đính kèm email hoặc văn bản xác nhận của khách hàng."
      lastSend={send ? { label: String(send.round), actor: send.by, channel: send.channel ? CHANNEL_LABEL[send.channel] : undefined, recipient: send.recipient ?? undefined, at: send.at } : null}
      agreedHint="Khách hàng chấp nhận nội dung bảng giá đã gửi."
      footer="Phản hồi được lưu cùng phiên bản bảng giá đã gửi."
      save={async (input) => onSaved(await priceListsApi.respond(p.code, { result: input.result, responseDate: input.responseDate, note: input.note, file: input.file }), input.result)}
      describeError={(e) => ({ message: priceListErrorMessage(e), fields: priceListFieldErrors(e) })}
      onClose={onClose} />
  );
}
