import { useCallback, useEffect, useState } from 'react';
import { Navigate, useSearchParams } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Icon } from '@/components/icon/Icon';
import { StatisticTabs } from '@/components/data-table/RecordViews';
import { ROUTES } from '@/constants/routes';
import { APPROVALS_CHANGED } from '../api/approvalEvents';
import { ApprovalInboxPage } from './ApprovalInboxPage';
import { ContractExitQueue } from './ContractExitPages';

export function LegalReviewHistoryRedirect() {
  const [params] = useSearchParams();
  const query = new URLSearchParams(params);
  query.set('tab', 'done');
  return <Navigate replace to={{ pathname: ROUTES.approvalLegal, search: query.toString() }} />;
}

export function LegalReviewWorkspace() {
  const [params, setParams] = useSearchParams();
  const tab = params.get('tab');
  const active = tab === 'exits' || tab === 'done' ? tab : 'pending';
  const [revision, setRevision] = useState(0);
  const [pending, setPending] = useState<number>();
  const [exits, setExits] = useState<number>();
  const [done, setDone] = useState<number>();
  const clearCounts = useCallback(() => {
    setPending(undefined);
    setExits(undefined);
    setDone(undefined);
  }, []);
  const refresh = () => {
    clearCounts();
    setRevision(value => value + 1);
  };
  useEffect(() => {
    window.addEventListener(APPROVALS_CHANGED, clearCounts);
    return () => window.removeEventListener(APPROVALS_CHANGED, clearCounts);
  }, [clearCounts]);
  const tabs = [
    { id: 'pending', label: 'Chờ rà soát', count: pending },
    { id: 'exits', label: 'Hủy / chấm dứt', count: exits },
    { id: 'done', label: 'Đã rà soát', count: done },
  ];

  return <>
    <header className="page-header">
      <div className="page-header__title"><h1>Rà soát pháp lý</h1></div>
      <Button variant="ghost" className="btn--icon" aria-label="Làm mới" title="Làm mới" onClick={refresh}>
        <Icon name="refresh" size={16} />
      </Button>
    </header>
    <section className="legal-review-workspace">
      <StatisticTabs label="Nhóm hồ sơ pháp lý" selected={active}
        items={tabs.map(({ id, label, count }) => ({ value: id, label, count }))}
        onSelect={value => { if (active !== value) setParams(value === 'pending' ? {} : { tab: value }); }} />
      <div>
        <ApprovalInboxPage step="legal" embedded active={active === 'pending'} refreshVersion={revision} onCount={setPending} />
        <ContractExitQueue legal active={active === 'exits'} refreshVersion={revision} onCount={setExits} />
        <ApprovalInboxPage step="legal" embedded done active={active === 'done'} refreshVersion={revision} onCount={setDone} />
      </div>
    </section>
  </>;
}
