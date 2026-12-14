import { useState } from 'react';
import { Navigate, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { Icon } from '@/components/icon/Icon';
import { ROUTES } from '@/constants/routes';
import { PaymentListPage } from './PaymentListPage';
import { PaymentApprovalInboxPage } from './PaymentApprovalInboxPage';
import { PaymentCancellationListPage } from './PaymentCancellationListPage';

export function AccountingPaymentsPage() {
  const { user, can } = useAuth();
  const [params, setParams] = useSearchParams();
  const [refresh, setRefresh] = useState(0);
  if (user?.departmentInfo.workspace !== 'ke-toan') return <PaymentListPage />;

  const views = [
    { id: '', label: 'Danh sách', allowed: true },
    { id: 'approval', label: 'Duyệt thanh toán', allowed: can('approvals.approve') },
    { id: 'cancel', label: 'Đề nghị hủy', allowed: can('payments.cancel') },
  ].filter(view => view.allowed);
  const active = views.find(view => view.id === params.get('view'))?.id ?? '';

  return <div className="pay-page">
    <header className="page-header">
      <div className="page-header__title"><h1>Bảng thanh toán</h1></div>
      <div className="page-header__actions">
        <Button variant="ghost" className="btn--icon" aria-label="Làm mới" title="Làm mới" onClick={() => setRefresh(value => value + 1)}><Icon name="refresh" size={16} /></Button>
        {user.primaryRole.code === 'TP_KTOAN' && can('payments.view') && can('approvals.assign') &&
          <ButtonLink to={ROUTES.paymentAssignments} variant="secondary">Bảng chờ phân công</ButtonLink>}
        {can('payments.create') && <ButtonLink to={ROUTES.paymentCreate}><Icon name="file-plus" size={16} /> Lập bảng</ButtonLink>}
      </div>
    </header>
    <section className="finance-list accounting-payments">
      <div className="profile-tabs" role="group" aria-label="Nghiệp vụ thanh toán">
        {views.map(view => <button key={view.id} type="button" aria-pressed={active === view.id}
          className={active === view.id ? 'profile-tabs__tab profile-tabs__tab--active' : 'profile-tabs__tab'}
          onClick={() => { if (active !== view.id) setParams(view.id ? { view: view.id } : {}); }}>{view.label}</button>)}
      </div>
      {active === 'approval' ? <PaymentApprovalInboxPage key={refresh} embedded />
        : active === 'cancel' ? <PaymentCancellationListPage key={refresh} embedded />
          : <PaymentListPage key={refresh} embedded />}
    </section>
  </div>;
}

export function AccountingPaymentLegacyPage({ view }: { view: 'approval' | 'cancel' }) {
  const { user, can } = useAuth();
  const [params] = useSearchParams();
  if (user?.departmentInfo.workspace === 'ke-toan' && can('payments.view')) {
    const next = new URLSearchParams(params);
    next.set('view', view);
    return <Navigate replace to={{ pathname: ROUTES.payments, search: next.toString() }} />;
  }
  return view === 'approval' ? <PaymentApprovalInboxPage /> : <PaymentCancellationListPage />;
}
