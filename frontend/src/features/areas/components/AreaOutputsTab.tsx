import { useEffect, useState } from 'react';
import { Link, useLocation, useSearchParams } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { useToast } from '@/components/feedback/Toast';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { ApiError } from '@/lib/http/client';
import '@/features/pricing/pages/PriceList.css';
import { exportAreaOutputs, fetchAreaOutputs } from '../api/areaOutputsApi';
import type { Area, AreaOutputPeriodStatus, AreaOutputQuery, AreaOutputRow, AreaOutputs } from '../types/area';
import { SummaryCard } from './AreaRecordTabs';
import { ReportExportDialog, type ReportFormat } from './ReportExportDialog';

const PERIOD_STATUS: Record<Exclude<AreaOutputPeriodStatus, 'open'>, { label: string; tone: BadgeTone }> = {
  reconciled: { label: 'Đã đối soát', tone: 'info' },
  locked: { label: 'Đã khóa kỳ', tone: 'success' },
};
const NO_FILTER = { ofrom: '', oto: '', ocustomer: '', oservice: '', osub: '', ochildren: '' };
const quantityFormat = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 3 });

type State = { status: 'loading' } | { status: 'error' } | { status: 'forbidden' } | { status: 'ok'; data: AreaOutputs };

function periodLabel(period: string) {
  const [year, month] = period.split('-');
  return `${month}/${year}`;
}

const PERIOD_MONTHS = 36;

/** Các kỳ yyyy-MM từ tháng hiện tại lùi lại 36 tháng, kèm kỳ đang chọn nếu nằm ngoài khoảng đó. */
function periodOptions(...selected: string[]) {
  const now = new Date();
  const periods = Array.from({ length: PERIOD_MONTHS }, (_, i) => {
    const d = new Date(now.getFullYear(), now.getMonth() - i, 1);
    return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}`;
  });
  return [...new Set([...periods, ...selected.filter(Boolean)])].sort().reverse();
}

/** Danh sách sản lượng của hợp đồng trong đúng kỳ của dòng. */
function outputListLink(row: AreaOutputRow) {
  const [year, month] = row.period.split('-').map(Number);
  const lastDay = new Date(year, month, 0).getDate();
  const params = new URLSearchParams({ contractId: row.contractId, from: `${row.period}-01`, to: `${row.period}-${String(lastDay).padStart(2, '0')}` });
  return `${ROUTES.outputs}?${params}`;
}

export function AreaOutputsTab({ area }: { area: Area }) {
  const [params, setParams] = useSearchParams();
  const location = useLocation();
  const { showToast } = useToast();
  const query: AreaOutputQuery = {
    from: params.get('ofrom') ?? '',
    to: params.get('oto') ?? '',
    customer: params.get('ocustomer') ?? '',
    service: params.get('oservice') ?? '',
    subArea: params.get('osub') ?? '',
    includeChildren: params.get('ochildren') === '1',
  };
  const [state, setState] = useState<State>({ status: 'loading' });
  const [attempt, setAttempt] = useState(0);
  const [exporting, setExporting] = useState(false);
  const periodError = query.from && query.to && query.from > query.to ? 'Đến kỳ phải sau hoặc bằng từ kỳ.' : '';
  // Khoảng kỳ sai chưa được áp dụng.
  const applied = { ...query, from: periodError ? '' : query.from, to: periodError ? '' : query.to };
  const key = JSON.stringify(applied);

  useEffect(() => {
    let current = true;
    setState({ status: 'loading' });
    fetchAreaOutputs(area.code, applied)
      .then((data) => current && setState({ status: 'ok', data }))
      .catch((error) => current && setState({ status: error instanceof ApiError && error.status === 403 ? 'forbidden' : 'error' }));
    return () => {
      current = false;
    };
    // key thay cho applied vì applied là đối tượng mới ở mỗi lần dựng.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [area.code, key, attempt]);

  function apply(changes: Record<string, string>) {
    const next = new URLSearchParams(params);
    Object.entries(changes).forEach(([name, value]) => (value ? next.set(name, value) : next.delete(name)));
    setParams(next, { replace: true, state: location.state });
  }

  async function download(format: ReportFormat) {
    await exportAreaOutputs(area.code, format, applied);
    showToast({ title: 'Đã xuất báo cáo', description: `Sản lượng ${area.code} (.${format}).` });
  }

  const data = state.status === 'ok' ? state.data : null;
  const range = data ? `${periodLabel(data.from)} – ${periodLabel(data.to)}` : '';
  const filtered = !!(query.customer || query.service || query.subArea || query.includeChildren);
  type Chip = { label: string; clear: Record<string, string> };
  const chips = ([
    (query.from || query.to || filtered) && !periodError && range && { label: range, clear: { ofrom: '', oto: '' } },
    query.customer && { label: query.customer, clear: { ocustomer: '' } },
    query.service && { label: query.service, clear: { oservice: '' } },
    query.subArea && { label: `Phân khu ${query.subArea}`, clear: { osub: '' } },
    query.includeChildren && { label: 'Bao gồm khu vực con', clear: { ochildren: '' } },
  ] as (Chip | false | '')[]).filter((chip): chip is Chip => !!chip);
  const from = query.from || data?.from || '';
  const to = query.to || data?.to || '';
  const periods = periodOptions(from, to);

  return (
    <>
      <div className="area-report-filter area-report-filter--output">
        <label className="area-field">
          <span>Từ kỳ</span>
          <select className="price-input" value={from} onChange={(e) => apply({ ofrom: e.target.value })}>
            {periods.map((period) => <option key={period} value={period}>{periodLabel(period)}</option>)}
          </select>
        </label>
        <label className="area-field">
          <span>Đến kỳ</span>
          <select className="price-input" value={to} aria-invalid={!!periodError} onChange={(e) => apply({ oto: e.target.value })}>
            {periods.map((period) => <option key={period} value={period}>{periodLabel(period)}</option>)}
          </select>
          {periodError && <small className="area-inline-error" role="alert">{periodError}</small>}
        </label>
        <label className="area-field">
          <span>Khách hàng / hãng tàu</span>
          <select className="price-input" value={query.customer} onChange={(e) => apply({ ocustomer: e.target.value })}>
            <option value="">Tất cả</option>
            {data?.customers.map((name) => <option key={name} value={name}>{name}</option>)}
          </select>
        </label>
        <label className="area-field">
          <span>Loại dịch vụ</span>
          <select className="price-input" value={query.service} onChange={(e) => apply({ oservice: e.target.value })}>
            <option value="">Tất cả</option>
            {data?.services.map((name) => <option key={name} value={name}>{name}</option>)}
          </select>
        </label>
        <label className="area-field">
          <span>Phân khu trực thuộc</span>
          <select className="price-input" value={query.subArea} onChange={(e) => apply({ osub: e.target.value })}>
            <option value="">Tất cả</option>
            {data?.subAreas.map((sub) => <option key={sub.code} value={sub.code}>{sub.code} – {sub.name}</option>)}
          </select>
        </label>
        <label className="area-report-filter__check">
          <input type="checkbox" checked={query.includeChildren} onChange={(e) => apply({ ochildren: e.target.checked ? '1' : '' })} /> Bao gồm khu vực con
        </label>
        <Button variant="secondary" className="area-report-filter__export" disabled={!data} onClick={() => setExporting(true)}>
          Xuất báo cáo
        </Button>
      </div>
      {chips.length > 0 && (
        <div className="area-chips area-report-chips">
          <span className="area-chips__label">Đang áp dụng:</span>
          {chips.map((chip) => (
            <span key={chip.label} className="area-chip">
              {chip.label}
              <button type="button" aria-label={`Bỏ điều kiện ${chip.label}`} onClick={() => apply(chip.clear)}><Icon name="x" size={12} /></button>
            </span>
          ))}
          <button type="button" className="area-filters__reset" onClick={() => apply(NO_FILTER)}>Xóa bộ lọc</button>
        </div>
      )}

      {state.status === 'forbidden' && (
        <Alert tone="warning" title="Bạn không có quyền xem sản lượng">Các thẻ thông tin khác của khu vực vẫn sử dụng được.</Alert>
      )}
      {state.status === 'error' && (
        <Alert tone="danger" title="Không tải được số liệu sản lượng"
          action={<button type="button" className="alert__link" onClick={() => setAttempt((n) => n + 1)}>Tải lại</button>}>
          Điều kiện lọc được giữ nguyên. Đây không phải khu vực không có sản lượng.
        </Alert>
      )}
      {state.status === 'loading' && <p className="area-loading">Đang tải sản lượng…</p>}
      {data && data.items.length === 0 && (filtered ? (
        <Alert tone="info" title="Không có sản lượng đáp ứng điều kiện lọc"
          action={<button type="button" className="alert__link" onClick={() => apply(NO_FILTER)}>Xóa bộ lọc</button>}>
          Bỏ bớt điều kiện hoặc chọn kỳ khác.
        </Alert>
      ) : (
        <Alert tone="info" title="Chưa có sản lượng ghi nhận tại khu vực trong kỳ đã chọn">Chọn kỳ khác để xem số liệu.</Alert>
      ))}

      {data && data.items.length > 0 && (
        <>
          <div className="summary-cards summary-cards--outputs">
            {data.totals.map((total) => (
              <SummaryCard
                key={`${total.label}:${total.unit}`}
                label={total.label}
                value={quantityFormat.format(total.quantity)}
                note={total.unit}
              />
            ))}
          </div>
          <section className="area-card">
            <div className="area-card__heading">
              <h2>Chi tiết theo hợp đồng và kỳ</h2>
              <p>Kỳ gần nhất trước, trong cùng kỳ xếp theo khách hàng · mã và tên khu vực theo snapshot lúc ghi nhận</p>
            </div>
            <div className="lookup-table__wrap">
              <table className="lookup-table lookup-table--static">
                <thead>
                  <tr>
                    <th scope="col">Kỳ</th>
                    <th scope="col">Khách hàng / hãng tàu</th>
                    <th scope="col">Số hợp đồng</th>
                    <th scope="col">Loại dịch vụ</th>
                    <th scope="col" className="area-output-qty">Số lượng</th>
                    <th scope="col">Khu vực (snapshot)</th>
                    <th scope="col">Tình trạng kỳ</th>
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((row) => (
                    <tr key={`${row.period}-${row.contractId}-${row.service}-${row.unit}-${row.areaCode}`}>
                      <td>
                        <span className="lookup-table__stack">
                          <span>{periodLabel(row.period)}</span>
                          {row.periodStatus === 'open' && <small className="area-output-open">Mở</small>}
                        </span>
                      </td>
                      <td>{row.customer}</td>
                      <td>
                        {data.canOpenOutputs ? (
                          <Link to={outputListLink(row)} className="area-code">{row.contract}</Link>
                        ) : (
                          <span>{row.contract}</span>
                        )}
                      </td>
                      <td>{row.service}</td>
                      <td className="area-output-qty">{quantityFormat.format(row.quantity)} {row.unit}</td>
                      <td>{row.areaCode} · {row.areaName}</td>
                      <td>
                        {row.periodStatus === 'open' ? (
                          <span className="lookup-table__stack">
                            <strong className="area-output-open">Mở</strong>
                            <small>Số liệu tạm, có thể thay đổi đến khi khóa kỳ</small>
                          </span>
                        ) : (
                          <StatusBadge {...PERIOD_STATUS[row.periodStatus]} />
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>
        </>
      )}

      {exporting && data && (
        <ReportExportDialog
          title="Xuất báo cáo sản lượng"
          summary={`${area.code} · ${range} · ${filtered ? chips.filter((c) => c.label !== range).map((c) => c.label).join(', ') : 'Tất cả khách hàng, dịch vụ'}`}
          onExport={download}
          onClose={() => setExporting(false)}
        />
      )}
    </>
  );
}
