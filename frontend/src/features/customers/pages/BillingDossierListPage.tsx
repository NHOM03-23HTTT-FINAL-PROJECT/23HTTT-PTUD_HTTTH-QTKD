import { useEffect, useState } from 'react';
import { ButtonLink } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { ROUTES } from '@/constants/routes';
import '@/features/pricing/pages/PriceList.css';
import { formatDateTime } from '@/utils/format';
import { billingDossierApi, type SuspendedCustomer } from '../api/billingDossierApi';

type State = { kind: 'loading' } | { kind: 'ok'; items: SuspendedCustomer[] } | { kind: 'error' };

/** Khách hàng đang tạm ngưng mà Phòng Kế toán cần hoàn thiện hồ sơ tính phí. */
export function BillingDossierListPage() {
  const [state, setState] = useState<State>({ kind: 'loading' });

  useEffect(() => {
    const controller = new AbortController();
    billingDossierApi.customers(controller.signal)
      .then((items) => setState({ kind: 'ok', items }))
      .catch(() => { if (!controller.signal.aborted) setState({ kind: 'error' }); });
    return () => controller.abort();
  }, []);

  return (
    <>
      <div className="page-header">
        <div className="page-header__title">
          <h1>Khách hàng tạm ngưng</h1>
          <p>Hoàn thiện hồ sơ tính phí cho phần việc đã thực hiện của khách hàng đang tạm ngưng.</p>
        </div>
      </div>
      <section className="price-card">
        {state.kind === 'loading' && <p role="status">Đang tải khách hàng…</p>}
        {state.kind === 'error' && <Alert tone="danger" title="Không tải được danh sách">Vui lòng tải lại trang.</Alert>}
        {state.kind === 'ok' && state.items.length === 0 && <p className="price-empty">Không có khách hàng nào đang tạm ngưng.</p>}
        {state.kind === 'ok' && state.items.length > 0 && (
          <div className="price-table-wrap">
            <table className="price-table">
              <thead><tr><th>Khách hàng</th><th>Tạm ngưng từ</th><th>Lý do</th><th /></tr></thead>
              <tbody>
                {state.items.map((c) => (
                  <tr key={c.code}>
                    <td><strong>{c.name}</strong><div className="price-table__sub">{c.code}</div></td>
                    <td>{c.suspendedAt ? formatDateTime(c.suspendedAt) : '—'}</td>
                    <td>{c.reason ?? '—'}</td>
                    <td><ButtonLink variant="secondary" to={ROUTES.billingDossier(c.code)}>Hồ sơ tính phí</ButtonLink></td>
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
