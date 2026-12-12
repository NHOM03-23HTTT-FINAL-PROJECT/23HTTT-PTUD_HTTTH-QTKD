import { formatDate } from '@/utils/format';

export function ContractInfoCard({ startDate, endDate }: { startDate: string; endDate: string }) {
  return <div className="contract-info"><dl>
    <div><dt>Ngày bắt đầu hợp đồng</dt><dd>{formatDate(startDate)}</dd></div>
    <div><dt>Ngày kết thúc hợp đồng</dt><dd>{formatDate(endDate)}</dd></div>
  </dl></div>;
}
