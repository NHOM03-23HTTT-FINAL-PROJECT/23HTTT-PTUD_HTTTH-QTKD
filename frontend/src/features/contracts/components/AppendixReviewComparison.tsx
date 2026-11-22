import { Link } from 'react-router-dom';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { formatDate, formatMoney } from '@/utils/format';
import type { ReviewAppendix, ReviewRelatedAppendix } from '../api/approvalApi';
import { ADJUSTMENT_LABELS, documentBadge } from '../utils/documentPresentation';

type Row = { key: string; label: string; parent: string; appendix: string };

const period = (from: string, until: string | null) => `${formatDate(from)} – ${until ? formatDate(until) : 'hết hiệu lực hợp đồng'}`;

function rows(a: ReviewAppendix): Row[] {
  const p = a.parent;
  const result: Row[] = [
    { key: 'period', label: 'Thời gian áp dụng', parent: period(p.startDate, p.endDate), appendix: period(a.effectiveFrom, a.applicableUntil) },
    { key: 'value', label: 'Giá trị hợp đồng', parent: formatMoney(p.value), appendix: 'Không điều chỉnh' },
  ];
  if (a.adjustmentTypes.includes('extension'))
    result.push({ key: 'extension', label: 'Ngày kết thúc hợp đồng', parent: formatDate(a.originalEndDate ?? p.endDate), appendix: a.newContractEndDate ? formatDate(a.newContractEndDate) : '—' });
  if (a.adjustmentTypes.includes('services'))
    result.push({ key: 'services', label: 'Dịch vụ · khu vực',
      parent: p.services.map(s => `${s.name}${s.area ? ` · ${s.area}` : ''}`).join('\n') || '—',
      appendix: a.serviceChanges.map(c => `${c.operation === 'add' ? 'Thêm' : 'Bỏ'}: ${c.service}${c.area ? ` · ${c.area}` : ''}`).join('\n') || '—' });
  if (a.adjustmentTypes.includes('terms'))
    result.push({ key: 'terms', label: 'Điều khoản', parent: a.termsBefore || 'Phụ lục không ghi nội dung trước điều chỉnh', appendix: a.termsAfter || '—' });
  if (a.adjustmentTypes.includes('other'))
    result.push({ key: 'other', label: a.otherName || 'Nội dung khác', parent: a.otherBefore || '—', appendix: a.otherAfter || '—' });
  return result;
}

const text = (value: string) => <span className="appendix-detail__text">{value}</span>;

export function AppendixReviewComparison({ appendix, showRelated }: { appendix: ReviewAppendix; showRelated: boolean }) {
  const columns: Column<Row>[] = [
    { key: 'label', header: 'Nội dung', width: 170, render: r => <strong>{r.label}</strong> },
    { key: 'parent', header: `Hợp đồng gốc ${appendix.parent.code}`, render: r => text(r.parent) },
    { key: 'appendix', header: 'Phụ lục điều chỉnh', render: r => text(r.appendix) },
  ];
  const relatedColumns: Column<ReviewRelatedAppendix>[] = [
    { key: 'code', header: 'Mã phụ lục', width: 130, render: r => <Link className="contract-link" to={ROUTES.appendixDetail(r.code)}>{r.code}</Link> },
    { key: 'types', header: 'Loại điều chỉnh', render: r => r.adjustmentTypes.map(t => ADJUSTMENT_LABELS[t]).join(', ') },
    { key: 'status', header: 'Trạng thái', width: 140, render: r => <StatusBadge {...documentBadge(r.status)} /> },
    { key: 'period', header: 'Thời gian áp dụng', width: 220, render: r => period(r.effectiveFrom, r.appliesUntil) },
    { key: 'overlap', header: '', width: 110, render: r => r.overlaps ? <StatusBadge label="Chồng lấn" tone="warning" /> : null },
  ];
  return <div className="appendix-detail__adjustment">
    <h3>Đối chiếu với hợp đồng gốc</h3>
    <DataTable columns={columns} rows={rows(appendix)} rowKey={r => r.key} />
    {showRelated && <>
      <h3>Phụ lục liên quan của hợp đồng {appendix.parent.code}</h3>
      <DataTable columns={relatedColumns} rows={appendix.related} rowKey={r => r.code} emptyText="Không có phụ lục khác đã ký hoặc đang xử lý." />
    </>}
  </div>;
}
