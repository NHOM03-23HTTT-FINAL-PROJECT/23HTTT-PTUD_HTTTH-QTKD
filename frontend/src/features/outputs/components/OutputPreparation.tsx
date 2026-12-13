import { Link, useSearchParams } from 'react-router-dom';
import { Button, ButtonLink } from '@/components/button/Button';
import { LIST_PAGE_SIZE, Pagination } from '@/components/data-table/Pagination';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { outputsApi } from '../api/outputsApi';
import { useOutputRequest } from '../hooks/useOutputRequest';
import type { PreparedPeriod } from '../types/output';
import { formatPeriod } from '../utils/outputFormat';
import { groupPeriods, preparationParams, readPreparation, reasons, returned, statuses } from '../utils/outputPreparation';
import { OutputHeader, Panel, RequestState } from './OutputLayout';
import { PeriodBadge } from './OutputStatus';
import { PreparationFilters } from './PreparationFilters';
import './outputPreparation.css';

export function OutputPreparation() {
  const query = useOutputRequest(outputsApi.preparations);
  const [params, setParams] = useSearchParams();
  const filters = readPreparation(params);
  const periods = query.result ?? [];
  if (periods.some(p => !p.contractId || !p.customerId || !p.blockerSummary || typeof p.canSubmit !== 'boolean')) {
    return <RequestState error="API chưa cung cấp dữ liệu chuẩn bị khóa kỳ. Vui lòng cập nhật phiên bản API." retry={query.retry} />;
  }
  const groups = groupPeriods(periods, filters);
  const count = groups.reduce((sum, group) => sum + group.length, 0);
  const page = Math.max(1, Math.min(Math.ceil(groups.length / LIST_PAGE_SIZE), Number.parseInt(params.get('page') ?? '1', 10) || 1));
  const start = (page - 1) * LIST_PAGE_SIZE;
  return <div className="out-page out-preparation">
    <OutputHeader title="Chuẩn bị khóa kỳ" trail="Chuẩn bị khóa kỳ"
      subtitle="Đối chiếu sản lượng và kiểm tra điều kiện trình theo từng hợp đồng."
      actions={<>
        <Button variant="ghost" onClick={query.retry} disabled={query.pending}><Icon name="refresh" size={16} /> Làm mới</Button>
        <ButtonLink to={ROUTES.outputs} variant="secondary">Về danh sách</ButtonLink>
      </>} />
    <RequestState {...query} />
    {query.result && <>
      <PreparationFilters key={params.toString()} periods={periods} applied={filters}
        apply={next => setParams(preparationParams(next), { replace: true })} />
      <Panel title={<span className="out-result-heading">{groups.length} hợp đồng
        <StatusBadge tone="info" label={`${count} kỳ sản lượng`} /></span>}>
        {!periods.length ? <p>Chưa có kỳ sản lượng trong phạm vi được cấp.</p>
          : !groups.length ? <div className="out-empty">
            <strong>Không có kỳ sản lượng phù hợp với bộ lọc.</strong>
            <Button variant="secondary" onClick={() => setParams({ 'trang-thai': 'all' }, { replace: true })}>Xem tất cả các kỳ</Button>
          </div>
          : groups.slice(start, start + LIST_PAGE_SIZE).map(group =>
            <ContractPeriods key={group[0].contractId} periods={group} expanded={groups.length === 1} />)}
        {groups.length > LIST_PAGE_SIZE && <Pagination page={page} total={groups.length} size={LIST_PAGE_SIZE} unit="hợp đồng"
          onPageChange={next => setParams(preparationParams(filters, next))} />}
      </Panel>
    </>}
  </div>;
}

function ContractPeriods({ periods, expanded }: { periods: PreparedPeriod[]; expanded: boolean }) {
  const { contractCode, customer } = periods[0];
  const drafts = periods.filter(p => p.status === 'Draft');
  const ready = drafts.filter(p => p.canSubmit).length;
  const rework = drafts.filter(returned).length;
  const counts = statuses.filter(x => x.value !== 'all' && x.value !== 'returned')
    .map(x => ({ ...x, count: periods.filter(p => p.status === x.value).length })).filter(x => x.count);
  return <details className="out-contract-periods" open={expanded}>
    <summary>
      <Icon name="chevron" size={16} />
      <div>
        <div className="out-contract-title"><strong>{contractCode}</strong> {customer}</div>
        <small>{counts.map(x => `${x.count} kỳ ${x.label.toLocaleLowerCase('vi')}`).join(' · ')}</small>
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
        <td><Link to={ROUTES.outputPeriod(p.id)}>Xem kỳ</Link></td>
      </tr>)}</tbody>
    </table></div>
  </details>;
}
