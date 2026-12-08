import { useEffect, useState } from 'react';
import { Link, useLocation, useSearchParams } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { useToast } from '@/components/feedback/Toast';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { ApiError } from '@/lib/http/client';
import '@/features/pricing/pages/PriceList.css';
import { exportAreaOutputs, fetchAreaOutputs } from '../api/areaOutputsApi';
import type { Area, AreaOutputPeriodStatus, AreaOutputQuery, AreaOutputRow, AreaOutputs } from '../types/area';
import { SummaryCard } from './AreaRecordTabs';

const PERIOD_STATUS: Record<AreaOutputPeriodStatus, { label: string; tone: BadgeTone }> = {
  open: { label: 'Mở', tone: 'warning' },
  reconciled: { label: 'Đã đối soát', tone: 'info' },
  locked: { label: 'Đã khóa kỳ', tone: 'success' },
};
const NO_FILTER = { ocustomer: '', oservice: '', osub: '', ochildren: '' };
const quantityFormat = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 3 });

type State = { status: 'loading' } | { status: 'error' } | { status: 'forbidden' } | { status: 'ok'; data: AreaOutputs };

function periodLabel(period: string) {
  const [year, month] = period.split('-');
  return `${month}/${year}`;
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
  const [exporting, setExporting] = useState<'xlsx' | 'pdf' | null>(null);
  const [exportFailed, setExportFailed] = useState(false);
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

  async function download(format: 'xlsx' | 'pdf') {
    setExporting(format);
    setExportFailed(false);
    try {
      await exportAreaOutputs(area.code, format, applied);
      showToast({ title: 'Đã xuất báo cáo', description: `Sản lượng ${area.code} (.${format}).` });
    } catch {
      setExportFailed(true);
    } finally {
      setExporting(null);
    }
  }

  if (state.status === 'forbidden')
    return (
      <section className="area-card">
        <div className="area-empty area-empty--inline area-empty--plain">
          <span className="area-empty__icon"><Icon name="lock" /></span>
          <h3>Bạn không có quyền xem sản lượng</h3>
        </div>
      </section>
    );

  const data = state.status === 'ok' ? state.data : null;
  const filtered = !!(query.customer || query.service || query.subArea || query.includeChildren);
  const hasOpenPeriod = !!data?.items.some((row) => row.periodStatus === 'open');

  return (
    <>
      {data && data.totals.length > 0 && (
        <div className="summary-cards">
          {data.totals.map((total) => (
            <SummaryCard key={total.unit} label={total.unit} value={quantityFormat.format(total.quantity)}
              note={`kỳ ${periodLabel(data.from)} – ${periodLabel(data.to)}`} icon="activity" />
          ))}
        </div>
      )}
      <section className="area-card">
        <div className="area-card__heading-row">
          <div className="area-card__heading">
            <h2>Sản lượng thực hiện{data ? ` (${data.items.length})` : ''}</h2>
            <p>
              {data ? `Kỳ ${periodLabel(data.from)} – ${periodLabel(data.to)}. ` : ''}
              Mỗi dòng là một hợp đồng trong một kỳ; kỳ gần nhất trước. Không cộng chung các đơn vị tính khác nhau.
            </p>
          </div>
          <div className="area-card__actions">
            <Button variant="secondary" disabled={!data || !!exporting} onClick={() => download('xlsx')}>
              {exporting === 'xlsx' ? 'Đang xuất…' : 'Xuất .xlsx'}
            </Button>
            <Button variant="secondary" disabled={!data || !!exporting} onClick={() => download('pdf')}>
              {exporting === 'pdf' ? 'Đang xuất…' : 'Xuất .pdf'}
            </Button>
          </div>
        </div>
        {exportFailed && (
          <p className="area-inline-error" role="alert">
            Xuất báo cáo thất bại, chưa có tập tin nào được tạo. Vui lòng thử lại.
          </p>
        )}

        <div className="price-filter area-contract-filter">
          <label>
            Từ kỳ <input className="price-input" type="month" value={query.from || data?.from || ''} onChange={(e) => apply({ ofrom: e.target.value })} />
          </label>
          <label>
            Đến kỳ <input className="price-input" type="month" value={query.to || data?.to || ''} onChange={(e) => apply({ oto: e.target.value })} />
          </label>
          <select className="price-input" aria-label="Lọc theo khách hàng" value={query.customer} onChange={(e) => apply({ ocustomer: e.target.value })}>
            <option value="">Mọi khách hàng/hãng tàu</option>
            {data?.customers.map((name) => <option key={name} value={name}>{name}</option>)}
          </select>
          <select className="price-input" aria-label="Lọc theo dịch vụ" value={query.service} onChange={(e) => apply({ oservice: e.target.value })}>
            <option value="">Mọi loại dịch vụ</option>
            {data?.services.map((name) => <option key={name} value={name}>{name}</option>)}
          </select>
          {!!data?.subAreas.length && (
            <select className="price-input" aria-label="Lọc theo phân khu" value={query.subArea} onChange={(e) => apply({ osub: e.target.value })}>
              <option value="">Toàn khu vực {area.code}</option>
              {data.subAreas.map((sub) => <option key={sub.code} value={sub.code}>{sub.code} – {sub.name}</option>)}
            </select>
          )}
          <label>
            <input type="checkbox" checked={query.includeChildren} onChange={(e) => apply({ ochildren: e.target.checked ? '1' : '' })} /> Bao gồm khu vực con
          </label>
          {filtered && (
            <button type="button" className="area-filters__reset" onClick={() => apply(NO_FILTER)}>Xóa bộ lọc</button>
          )}
        </div>
        {periodError && <p className="area-inline-error" role="alert">{periodError}</p>}
        {hasOpenPeriod && (
          <p className="area-output-note">
            <Icon name="info" /> Dòng thuộc kỳ Mở là số liệu tạm, có thể thay đổi đến khi khóa kỳ.
          </p>
        )}

        {state.status === 'loading' && <p className="area-loading">Đang tải sản lượng…</p>}
        {state.status === 'error' && (
          <div className="area-empty area-empty--inline area-empty--plain">
            <span className="area-empty__icon area-empty__icon--danger"><Icon name="x-circle" /></span>
            <h3>Không tải được sản lượng</h3>
            <p>Điều kiện lọc được giữ nguyên.</p>
            <Button variant="secondary" onClick={() => setAttempt((n) => n + 1)}>Thử lại</Button>
          </div>
        )}
        {data && data.items.length === 0 && (
          <div className="area-empty area-empty--inline area-empty--plain">
            <span className="area-empty__icon"><Icon name="activity" /></span>
            <h3>{filtered ? 'Không có sản lượng đáp ứng điều kiện lọc' : 'Chưa có sản lượng ghi nhận tại khu vực trong kỳ đã chọn'}</h3>
            {filtered && <button type="button" className="area-filters__reset" onClick={() => apply(NO_FILTER)}>Xóa bộ lọc</button>}
          </div>
        )}
        {data && data.items.length > 0 && (
          <div className="lookup-table__wrap">
            <table className="lookup-table lookup-table--static">
              <thead>
                <tr>
                  <th scope="col">Kỳ</th>
                  <th scope="col">Khách hàng/hãng tàu</th>
                  <th scope="col">Số hợp đồng</th>
                  <th scope="col">Dịch vụ</th>
                  <th scope="col" className="area-output-qty">Số lượng</th>
                  <th scope="col">Khu vực</th>
                  <th scope="col">Tình trạng kỳ</th>
                </tr>
              </thead>
              <tbody>
                {data.items.map((row) => (
                  <tr key={`${row.period}-${row.contractId}-${row.service}-${row.unit}-${row.areaCode}`}>
                    <td>{periodLabel(row.period)}</td>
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
                    <td>
                      <span className="lookup-table__stack">
                        <span>{row.areaCode}</span>
                        <small>{row.areaName}</small>
                      </span>
                    </td>
                    <td>
                      <span className="lookup-table__stack lookup-table__stack--badges">
                        <StatusBadge {...PERIOD_STATUS[row.periodStatus]} />
                        {row.periodStatus === 'open' && <small>Số liệu tạm</small>}
                      </span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </>
  );
}
