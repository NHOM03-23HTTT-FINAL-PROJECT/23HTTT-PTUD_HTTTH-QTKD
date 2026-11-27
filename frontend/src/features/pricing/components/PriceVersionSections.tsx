import { Link } from 'react-router-dom';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import '@/features/contracts/components/RelatedAppendices.css';
import '@/features/contracts/pages/Contracts.css';
import { formatDate, formatMoney } from '@/utils/format';
import type { PriceVersionItem } from '../types/priceList';
import { PRICE_LIST_STATUS_BADGE } from '../utils/priceListPresentation';

const period = (v: PriceVersionItem) => `${v.effectiveFrom ? formatDate(v.effectiveFrom) : 'Chưa nhập'} – ${v.effectiveTo ? formatDate(v.effectiveTo) : 'Chưa nhập'}`;
const badge = (status: string) => PRICE_LIST_STATUS_BADGE[status] ?? { label: status, tone: 'neutral' as const };

type Line = PriceVersionItem['lines'][number];
const price = (line?: Line) => line?.unitPrice == null ? 'Chưa nhập' : `${formatMoney(line.unitPrice)} / ${line.unit ?? '—'} · thuế ${line.taxRate}%`;

function change(before?: Line, after?: Line) {
  if (before?.unitPrice == null || after?.unitPrice == null) return '—';
  // Amounts in different units cannot be subtracted.
  if (before.unit !== after.unit) return 'Đổi đơn vị tính';
  const difference = after.unitPrice - before.unitPrice;
  if (difference === 0) return before.taxRate === after.taxRate ? 'Giữ nguyên' : 'Đổi thuế suất';
  const percent = before.unitPrice ? ` (${(difference / before.unitPrice * 100).toLocaleString('vi-VN', { maximumFractionDigits: 2, signDisplay: 'always' })}%)` : '';
  return `${difference > 0 ? 'Tăng' : 'Giảm'} ${formatMoney(Math.abs(difference))}${percent}`;
}

export function PriceVersionComparison({ current, source }: { current: PriceVersionItem; source: PriceVersionItem }) {
  const key = (l: Line) => `${l.serviceId}:${l.areaId ?? ''}`;
  const lines = [...new Map([...source.lines, ...current.lines].map((l) => [key(l), l])).entries()];
  return (
    <section className="price-card">
      <h2>Đối chiếu với bản nguồn {source.code}</h2>
      <p className="price-card__hint">Phiên bản {current.versionNo} điều chỉnh từ phiên bản {source.versionNo}.</p>
      <div className="price-table-wrap">
        <table className="price-table">
          <thead><tr><th>Nội dung</th><th>Bản nguồn {source.code}</th><th>Phiên bản này</th><th>Thay đổi</th></tr></thead>
          <tbody>
            <tr><td>Thời gian hiệu lực</td><td>{period(source)}</td><td>{period(current)}</td><td>{period(source) === period(current) ? 'Giữ nguyên' : 'Đã đổi'}</td></tr>
            {lines.map(([id, line]) => {
              const before = source.lines.find((l) => key(l) === id);
              const after = current.lines.find((l) => key(l) === id);
              return (
                <tr key={id}>
                  <td>{line.serviceName}{line.areaName ? ` · ${line.areaName}` : ''}</td>
                  <td>{before ? price(before) : '—'}</td>
                  <td>{after ? price(after) : '—'}</td>
                  <td>{change(before, after)}</td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
    </section>
  );
}

export function RelatedPriceVersions({ versions, currentCode }: { versions: PriceVersionItem[]; currentCode: string }) {
  return (
    <section className="price-card">
      <h2>Phiên bản bảng giá</h2>
      <div className="contract-list__stack">
        {versions.map((v) => (
          <Link className="related-appendices__item" key={v.code} to={ROUTES.priceListDetail(v.code)} aria-current={v.code === currentCode ? 'page' : undefined}>
            <span className="related-appendices__title">{v.code} · Phiên bản {v.versionNo}{v.code === currentCode ? ' · Đang xem' : ''}</span>
            <p>{period(v)} · <StatusBadge {...badge(v.status)} />{v.sourceCode ? ` · Tạo từ ${v.sourceCode}` : ' · Bản gốc'}</p>
          </Link>
        ))}
      </div>
    </section>
  );
}
