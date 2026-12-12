import { useCallback, useState } from 'react';
import { Navigate, useSearchParams } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Icon } from '@/components/icon/Icon';
import { StatisticTabs } from '@/components/data-table/RecordViews';
import { ROUTES } from '@/constants/routes';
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
  const refresh = useCallback(() => {
    setPending(undefined);
    setExits(undefined);
    setDone(undefined);
    setRevision(value => value + 1);
  }, []);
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
      <div key={revision}>
        <div hidden={active !== 'pending'}><ApprovalInboxPage step="legal" embedded onCount={setPending} /></div>
        <div hidden={active !== 'exits'}><ContractExitQueue legal onCount={setExits} /></div>
        <div hidden={active !== 'done'}><ApprovalInboxPage step="legal" embedded done onCount={setDone} /></div>
      </div>
    </section>
  </>;
}
