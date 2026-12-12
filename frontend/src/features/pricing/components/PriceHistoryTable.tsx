import { CustomerHistoryTable } from '@/components/customer-confirmation/CustomerHistoryTable';
import { priceListsApi } from '../api/priceListsApi';
import type { PriceHistoryRow } from '../types/priceList';

/** "Lịch sử gửi & phản hồi khách hàng": mỗi lần gửi/phản hồi lưu riêng, không ghi đè lần trước. */
export function PriceHistoryTable({ code, rows }: { code: string; rows: PriceHistoryRow[] }) {
  return (
    <CustomerHistoryTable rows={rows} emptyText="Chưa gửi bảng giá cho khách hàng."
      hint="Mỗi lần gửi và phản hồi được lưu lại kèm nội dung bảng giá tại thời điểm đó; không ghi đè lần trước."
      sub={(r) => `Nội dung bản ${r.version}${r.outdated ? ' · đã được chỉnh sửa sau đó' : ''}`}
      onDownload={(r) => void priceListsApi.downloadResponseDocument(code, r.id, r.documentName ?? 'tai-lieu')} />
  );
}
