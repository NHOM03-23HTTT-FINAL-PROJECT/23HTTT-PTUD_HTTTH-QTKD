import { useEffect } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { Pagination } from '@/components/data-table/Pagination';
import { openPrimaryRowLink } from '@/components/data-table/rowNavigation';
import { ROUTES } from '@/constants/routes';
import { outputsApi } from '../api/outputsApi';
import { OutputHeader, Panel, RequestState } from '../components/OutputLayout';
import { PeriodBadge } from '../components/OutputStatus';
import { OutputPreparation } from '../components/OutputPreparation';
import { PreparationFilters } from '../components/PreparationFilters';
import { useOutputRequest } from '../hooks/useOutputRequest';
import { PERIOD_PAGE_SIZE, buildPeriodPageQuery, preparationParams, readPreparation } from '../utils/outputPreparation';
import { formatPeriod, outputDate } from '../utils/outputFormat';

export function OutputPeriodsPage() {
  const { user } = useAuth();
  if (user?.permissions.has('outputs.submit') && !user.permissions.has('outputs.lock')) return <OutputPreparation />;
  return <PeriodList />;
}

function PeriodList() {
  const { user } = useAuth();
  const manager = user?.permissions.has('outputs.lock');
  const defaultStatus = manager ? 'Confirmed' : 'all';
  const [params, setParams] = useSearchParams();
  const filters = readPreparation(params, defaultStatus);
  const requestedPage = Math.max(1, Number.parseInt(params.get('page') ?? '1', 10) || 1);
  const apiQuery = buildPeriodPageQuery(filters, requestedPage, { includePreparation: false });
  const query = useOutputRequest(signal => outputsApi.periodsPage(apiQuery, signal), apiQuery.toString());

  useEffect(() => {
    if (query.result && query.result.page < requestedPage) {
      setParams(preparationParams(filters, query.result.page, defaultStatus), { replace: true });
    }
  }, [query.result, requestedPage, filters, defaultStatus, setParams]);

  const result = query.result;
  const periods = result?.items ?? [];
  const reviewing = manager && filters.status === 'Confirmed';
  const managerTitle = reviewing ? 'Kỳ chờ xem xét' : 'Kỳ sản lượng';
  return <div className="out-page out-preparation">
    <OutputHeader title={manager ? managerTitle : 'Chuẩn bị khóa kỳ'}
      trail={manager ? managerTitle : 'Chuẩn bị khóa kỳ'}
      subtitle={reviewing ? 'Các bảng tổng hợp được chuyển đến trong phạm vi quản lý.' : 'Đối chiếu sản lượng theo từng hợp đồng và kỳ ghi nhận.'}
      actions={!manager && <ButtonLink to={ROUTES.outputs} variant="secondary">Về danh sách</ButtonLink>} />
    <RequestState {...query} />
    {result && <>
      <PreparationFilters key={params.toString()} mode="manager" contracts={result.contracts} customers={result.customers} applied={filters}
        apply={next => setParams(preparationParams(next, 1, defaultStatus), { replace: true })} />
      <Panel title={`${reviewing ? 'Bảng tổng hợp chờ xem xét' : 'Kỳ sản lượng'} (${result.total} kỳ)`}>
        {!result.contracts.length ? <p>Chưa có kỳ sản lượng trong phạm vi được cấp.</p>
          : !periods.length ? <div className="out-empty">
            <strong>Không có kỳ sản lượng phù hợp với bộ lọc.</strong>
            <Button variant="secondary" onClick={() => setParams({ 'trang-thai': 'all' }, { replace: true })}>Xem tất cả các kỳ</Button>
          </div>
          : <div className="out-table-wrap"><table className="out-table">
            <thead><tr><th>Hợp đồng</th><th>Khách hàng</th><th>Kỳ</th>{manager && <><th>Người chuyển</th><th>Thời gian chuyển</th></>}<th>Trạng thái</th></tr></thead>
            <tbody>{periods.map(period => <tr key={period.id} className="data-table__row--clickable" onClick={openPrimaryRowLink}>
              <td><Link to={ROUTES.outputPeriod(period.id)}>{period.contractCode}</Link></td><td>{period.customer}</td><td>{formatPeriod(period.billingPeriod)}</td>
              {manager && <><td>{period.submittedBy ?? '—'}</td><td>{outputDate(period.submittedAt)}</td></>}
              <td><PeriodBadge status={period.status} /></td>
            </tr>)}</tbody>
          </table></div>}
        {result.total > PERIOD_PAGE_SIZE && <Pagination page={result.page} total={result.total} size={PERIOD_PAGE_SIZE} unit="kỳ sản lượng"
          onPageChange={next => setParams(preparationParams(filters, next, defaultStatus))} />}
      </Panel>
    </>}
  </div>;
}
