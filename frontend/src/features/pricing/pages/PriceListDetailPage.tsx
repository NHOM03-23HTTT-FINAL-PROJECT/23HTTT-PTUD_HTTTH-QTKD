import { useEffect, useState } from 'react';
import { useLocation, useNavigate, useParams } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { ROUTES } from '@/constants/routes';
import { Alert } from '@/components/feedback/Alert';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { formatDate, formatDateTime, formatMoney } from '@/utils/format';
import { priceListsApi } from '../api/priceListsApi';
import type { PriceListDetail } from '../types/priceList';
import { PRICE_LIST_STATUS_BADGE, priceListErrorMessage } from '../utils/priceListPresentation';
import './PriceList.css';

type State = { kind: 'loading' } | { kind: 'ok'; data: PriceListDetail } | { kind: 'error'; error: unknown };

/** Frame 01.4 · chi tiết bảng giá dự thảo sau khi lập thành công. */
export function PriceListDetailPage() {
  const { code = '' } = useParams();
  const created = (useLocation().state as { created?: boolean } | null)?.created;
  const navigate = useNavigate();
  const [state, setState] = useState<State>({ kind: 'loading' });
  const [pending, setPending] = useState('');

  useEffect(() => {
    const controller = new AbortController();
    setState({ kind: 'loading' });
    priceListsApi.get(code, controller.signal)
      .then((data) => setState({ kind: 'ok', data }))
      .catch((error) => { if (!controller.signal.aborted) setState({ kind: 'error', error }); });
    return () => controller.abort();
  }, [code]);

  if (state.kind === 'loading') return <p role="status">Đang tải bảng giá…</p>;
  if (state.kind === 'error') return <Alert tone="danger" title="Không mở được bảng giá">{priceListErrorMessage(state.error)}</Alert>;
  const p = state.data;
  const badge = PRICE_LIST_STATUS_BADGE[p.status] ?? { label: p.status, tone: 'neutral' as const };

  return (
    <>
      <nav className="breadcrumb" aria-label="Đường dẫn">
        <span>Bảng giá</span><span className="breadcrumb__separator">/</span>
        <span className="breadcrumb__current" aria-current="page">{p.code}</span>
      </nav>
      <div className="page-header">
        <div className="page-header__title">
          <h1 className="price-title">Bảng giá {p.code} <StatusBadge label={badge.label} tone={badge.tone} /></h1>
          <p>{p.customerCode} · {p.customerName} · {p.contractCode} · Hiệu lực {formatDate(p.effectiveFrom)} – {formatDate(p.effectiveTo)}</p>
        </div>
        {p.status === 'Draft' && (
          <div className="page-header__actions">
            <Button variant="secondary" onClick={() => navigate(ROUTES.dashboard)}>Về danh sách</Button>
            <Button variant="secondary" className="btn--danger-outline" onClick={() => setPending('Hủy bảng giá (SYS-PRC-07)')}>Hủy bảng giá</Button>
            <Button variant="secondary" onClick={() => setPending('Chỉnh sửa bảng giá (SYS-PRC-08)')}>Chỉnh sửa</Button>
            <Button onClick={() => setPending('Gửi khách hàng (SYS-PRC-02)')}>Gửi khách hàng</Button>
            <Button variant="secondary" onClick={() => setPending('Trình duyệt bảng giá (SYS-PRC-09)')}>Trình duyệt</Button>
          </div>
        )}
      </div>
      {pending && <Alert tone="info" title="Chức năng chưa được triển khai">{pending} thuộc use case tiếp theo và chưa có trong phiên bản này.</Alert>}
      {created && (
        <Alert tone="success" title={`Đã lập bảng giá dự thảo ${p.code}`}>
          Bảng giá được lưu ở trạng thái Dự thảo lúc {formatDateTime(p.createdAt)} bởi {p.createdBy}. Rà soát lại rồi gửi khách hàng xác nhận ở bước tiếp theo.
        </Alert>
      )}
      <div className="price-layout">
        <div className="price-card price-sections">
          <section className="price-section">
            <h2>1. Khách hàng &amp; hợp đồng</h2>
            <dl className="price-read">
              <div><dt>Khách hàng</dt><dd>{p.customerCode} · {p.customerName}</dd></div>
              <div><dt>Hợp đồng</dt><dd>{p.contractCode} · {p.contractTitle}</dd></div>
              <div><dt>Thời hạn hợp đồng</dt><dd>{formatDate(p.contractStart)} – {formatDate(p.contractEnd)}</dd></div>
            </dl>
          </section>
          <section className="price-section">
            <h2>2. Phạm vi áp dụng</h2>
            <dl className="price-read">
              <div><dt>Dịch vụ áp dụng</dt><dd>{[...new Set(p.lines.map((l) => l.serviceName))].join(' · ')}</dd></div>
            </dl>
          </section>
          <section className="price-section">
            <h2>3. Thời gian hiệu lực</h2>
            <dl className="price-read price-read--two">
              <div><dt>Hiệu lực từ ngày</dt><dd>{formatDate(p.effectiveFrom)}</dd></div>
              <div><dt>Hiệu lực đến ngày</dt><dd>{formatDate(p.effectiveTo)}</dd></div>
            </dl>
          </section>
          <section className="price-section">
            <h2>4. Dòng giá</h2>
            <div className="price-table-wrap">
              <table className="price-table">
                <thead><tr><th>STT</th><th>Loại dịch vụ</th><th>Khu vực thực hiện</th><th>Đơn vị tính</th><th>Đơn giá (₫)</th><th>Thuế suất</th></tr></thead>
                <tbody>
                  {p.lines.map((line, i) => (
                    <tr key={`${line.serviceId}-${line.areaId}`}>
                      <td>{i + 1}</td><td>{line.serviceName}</td><td>{line.areaName ?? '—'}</td><td>{line.unit}</td>
                      <td>{formatMoney(line.unitPrice).replace(' ₫', '')}</td><td>{line.taxRate}%</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>
        </div>
        <aside className="price-side">
          <section className="price-card">
            <h2>Thông tin quản lý</h2>
            <p className="price-card__hint">Do hệ thống ghi nhận khi lưu.</p>
            <dl className="price-meta">
              <dt>Mã bảng giá</dt><dd>{p.code}</dd>
              <dt>Trạng thái</dt><dd><StatusBadge label={badge.label} tone={badge.tone} /></dd>
              <dt>Người lập</dt><dd>{p.createdBy}</dd>
              <dt>Thời điểm lập</dt><dd>{formatDateTime(p.createdAt)}</dd>
            </dl>
          </section>
        </aside>
      </div>
    </>
  );
}
