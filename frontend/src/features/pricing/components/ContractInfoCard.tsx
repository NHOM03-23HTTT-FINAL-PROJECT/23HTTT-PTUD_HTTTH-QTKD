import { Icon } from '@/components/icon/Icon';
import { formatDate } from '@/utils/format';
import type { PriceContractItem } from '../types/priceList';

type Props = { code: string; startDate: string; endDate: string; items: PriceContractItem[] };

/** Khung chỉ đọc "Thông tin hợp đồng … – lấy từ hồ sơ hợp đồng, không sửa tại đây" (frame 01.2). */
export function ContractInfoCard({ code, startDate, endDate, items }: Props) {
  const services = [...new Map(items.map((i) => [i.serviceId, `${i.serviceCode} ${i.serviceName}`])).values()];
  const areas = [...new Map(items.filter((i) => i.areaId).map((i) => [i.areaId, `${i.areaCode} · ${i.areaName}`])).values()];
  return (
    <div className="contract-info">
      <p className="contract-info__title"><Icon name="lock" /> Thông tin hợp đồng {code} – lấy từ hồ sơ hợp đồng, không sửa tại đây</p>
      <dl>
        <div><dt>Thời hạn hợp đồng</dt><dd>{formatDate(startDate)} – {formatDate(endDate)}</dd></div>
        <div><dt>Khu vực thực hiện</dt><dd>{areas.length ? areas.join(' · ') : '—'}</dd></div>
        <div className="contract-info__wide"><dt>Dịch vụ thuộc hợp đồng</dt><dd>{services.join(' · ')}</dd></div>
      </dl>
    </div>
  );
}
