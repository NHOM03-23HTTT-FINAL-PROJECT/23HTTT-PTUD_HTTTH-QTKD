import { useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { Pagination } from '@/components/data-table/Pagination';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { outputsApi } from '../api/outputsApi';
import { useOutputRequest } from '../hooks/useOutputRequest';
import type { PreparedPeriod } from '../types/output';
import { formatPeriod } from '../utils/outputFormat';
import { PERIOD_PAGE_SIZE, buildPeriodPageQuery, groupPagePeriods, preparationParams, readPreparation, reasons, returned, statuses } from '../utils/outputPreparation';
import { Notice, OutputHeader, Panel, RequestState } from './OutputLayout';
import { PeriodBadge } from './OutputStatus';
import { PreparationFilters } from './PreparationFilters';
import { RequestLockDialog } from './RequestLockDialog';
import './outputPreparation.css';

export function OutputPreparation() {
  const { user } = useAuth();
  const [params, setParams] = useSearchParams();
  const filters = readPreparation(params);
  const requestedPage = Math.max(1, Number.parseInt(params.get('page') ?? '1', 10) || 1);
  const apiQuery = buildPeriodPageQuery(filters, requestedPage, { includePreparation: true });
  const query = useOutputRequest(signal => outputsApi.periodsPage<PreparedPeriod>(apiQuery, signal), apiQuery.toString());
  const [lockDialog, setLockDialog] = useState<{ open: boolean; contractId?: string; billingPeriod?: string }>({ open: false });
  const [notice, setNotice] = useState('');

  useEffect(() => {
    if (query.result && query.result.page < requestedPage) {
      setParams(preparationParams(filters, query.result.page), { replace: true });
    }
  }, [query.result, requestedPage, filters, setParams]);

  const result = query.result;
  const periods = result?.items ?? [];
  const groups = groupPagePeriods(periods);
  const canSubmit = Boolean(user?.permissions.has('outputs.submit'));

  return <div className="out-page out-preparation">
    <OutputHeader title="Chuẩn bị khóa kỳ" trail="Chuẩn bị khóa kỳ"
      subtitle="Đối chiếu sản lượng và kiểm tra điều kiện trình theo từng hợp đồng."
      actions={<>
        <Button variant="ghost" onClick={query.retry} disabled={query.pending}><Icon name="refresh" size={16} /> Làm mới</Button>
        {canSubmit && <Button onClick={() => setLockDialog({ open: true })}>Yêu cầu khóa kỳ</Button>}
        <ButtonLink to={ROUTES.outputs} variant="secondary">Về danh sách</ButtonLink>
      </>} />
    {notice && <Notice tone="success">{notice}</Notice>}
    <RequestState {...query} />
    {result && <>
      <PreparationFilters key={params.toString()} contracts={result.contracts} customers={result.customers} applied={filters}
        apply={next => {
          setNotice('');
          setParams(preparationParams(next, 1), { replace: true });
        }} />
      <Panel title={<span className="out-result-heading">{result.totalContracts} hợp đồng
        <StatusBadge tone="info" label={`${result.total} kỳ sản lượng`} /></span>}>
        {!result.contracts.length ? <p>Chưa có kỳ sản lượng trong phạm vi được cấp.</p>
          : !result.total ? <div className="out-empty">
            <strong>Không có kỳ sản lượng phù hợp với bộ lọc.</strong>
            <Button variant="secondary" onClick={() => setParams({ 'trang-thai': 'all' }, { replace: true })}>Xem tất cả các kỳ</Button>
          </div>
          : groups.map(group =>
            <ContractPeriods
              key={group[0].contractId}
              periods={group}
              expanded={groups.length === 1}
              canSubmit={canSubmit}
              onRequestLock={p => setLockDialog({ open: true, contractId: p.contractId, billingPeriod: p.billingPeriod })}
            />)}
        {result.total > PERIOD_PAGE_SIZE && <Pagination page={result.page} total={result.total} size={PERIOD_PAGE_SIZE} unit="kỳ sản lượng"
          onPageChange={next => setParams(preparationParams(filters, next))} />}
      </Panel>
    </>}
    <RequestLockDialog
      open={lockDialog.open}
      initialContractId={lockDialog.contractId}
      initialBillingPeriod={lockDialog.billingPeriod}
      onClose={() => setLockDialog({ open: false })}
      onRefreshList={query.retry}
      onSubmitted={period => {
        setNotice(`Đã gửi yêu cầu khóa kỳ ${period.contractCode} · ${formatPeriod(period.billingPeriod)} cho Trưởng phòng Khai thác.`);
        query.retry();
      }}
    />
  </div>;
}

function ContractPeriods({ periods, expanded, canSubmit, onRequestLock }: {
  periods: PreparedPeriod[];
  expanded: boolean;
  canSubmit: boolean;
  onRequestLock: (period: PreparedPeriod) => void;
}) {
  const { contractCode, customer, contractTotalPeriods } = periods[0];
  const drafts = periods.filter(p => p.status === 'Draft');
  const ready = drafts.filter(p => p.canSubmit).length;
  const rework = drafts.filter(returned).length;
  const counts = statuses.filter(x => x.value !== 'all' && x.value !== 'returned')
    .map(x => ({ ...x, count: periods.filter(p => p.status === x.value).length })).filter(x => x.count);
  const pageNote = contractTotalPeriods && contractTotalPeriods > periods.length
    ? `Đang hiển thị ${periods.length}/${contractTotalPeriods} kỳ trên trang này`
    : '';
  const summaryText = [pageNote, counts.map(x => `${x.count} kỳ ${x.label.toLocaleLowerCase('vi')}`).join(' · ')].filter(Boolean).join(' · ');
  return <details className="out-contract-periods" open={expanded}>
    <summary>
      <Icon name="chevron" size={16} />
      <div>
        <div className="out-contract-title"><strong>{contractCode}</strong> {customer}</div>
        <small>{summaryText}</small>
      </div>
      <div className="out-actions">
        {rework > 0 && <StatusBadge tone="warning" label={`${rework} cần hoàn thiện`} />}
        {drafts.length > ready && <StatusBadge tone="danger" label={`${drafts.length - ready} bị chặn`} />}
        {ready > 0 && <StatusBadge tone="success" label={`${ready} đủ điều kiện trình`} />}
      </div>
    </summary>
    <div className="out-table-wrap"><table className="out-table" aria-label={`Kỳ sản lượng ${contractCode}`}>
      <thead><tr><th>Kỳ</th><th>Trạng thái</th><th>Điều kiện trình</th><th>Vướng mắc</th><th>Thao tác</th></tr></thead>
      <tbody>{periods.map(p => <tr key={p.id}>
        <td>{formatPeriod(p.billingPeriod)}</td>
        <td>{returned(p) ? <><StatusBadge label="Cần hoàn thiện" tone="warning" /><small>{p.returnReason}</small></>
          : <PeriodBadge status={p.status} />}</td>
        <td>{p.status !== 'Draft' ? '—' : p.canSubmit ? <StatusBadge label="Đủ điều kiện trình" tone="success" />
          : <StatusBadge label="Bị chặn" tone="danger" />}</td>
        <td>{Object.keys(p.blockerSummary).length === 0 ? '—' : reasons.filter(r => p.blockerSummary[r.value] > 0)
          .map(r => <div key={r.value}>{r.label} ({p.blockerSummary[r.value]} {r.value === 'AREA_SOURCE_UNRECEIVED' ? 'nguồn' : 'dòng'})</div>)}</td>
        <td>
          <div className="out-preparation-row-actions">
            <Link to={ROUTES.outputPeriod(p.id)}>Xem kỳ</Link>
            {canSubmit && p.status === 'Draft' && (
              <Button variant="ghost" onClick={() => onRequestLock(p)}>Yêu cầu khóa kỳ</Button>
            )}
          </div>
        </td>
      </tr>)}</tbody>
    </table></div>
  </details>;
}
