import { Link, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { ButtonLink } from '@/components/button/Button';
import { ROUTES } from '@/constants/routes';
import { outputsApi } from '../api/outputsApi';
import { ChoiceField } from '../components/OutputFormFields';
import { OutputHeader, Panel, RequestState } from '../components/OutputLayout';
import { PeriodBadge } from '../components/OutputStatus';
import { OutputPreparation } from '../components/OutputPreparation';
import { useOutputRequest } from '../hooks/useOutputRequest';
import type { OutputPeriod } from '../types/output';
import { formatPeriod, outputDate } from '../utils/outputFormat';

const STATUS_FILTERS = [
  { id: 'Draft', label: 'Chưa khóa', match: (period: OutputPeriod) => period.status === 'Draft' },
  { id: 'returned', label: 'Cần hoàn thiện', match: (period: OutputPeriod) => period.status === 'Draft' && !!period.returnReason },
  { id: 'Confirmed', label: 'Chờ xem xét', match: (period: OutputPeriod) => period.status === 'Confirmed' },
  { id: 'Locked', label: 'Đã khóa', match: (period: OutputPeriod) => period.status === 'Locked' },
];

export function OutputPeriodsPage() {
  const { user } = useAuth();
  if (user?.permissions.has('outputs.submit') && !user.permissions.has('outputs.lock')) return <OutputPreparation />;
  return <PeriodList />;
}

function PeriodList() {
  const { user } = useAuth();
  const manager = user?.permissions.has('outputs.lock');
  const query = useOutputRequest(outputsApi.periods);
  const [params, setParams] = useSearchParams();
  // Trưởng phòng mặc định xem kỳ chờ xem xét; "all" giữ lựa chọn "Tất cả" trên đường dẫn.
  const filter = STATUS_FILTERS.find(item => item.id === (params.get('trang-thai') ?? (manager ? 'Confirmed' : 'all')));
  const reviewing = manager && filter?.id === 'Confirmed';
  const periods = query.result?.filter(period => !filter || filter.match(period)) ?? [];
  const managerTitle = reviewing ? 'Kỳ chờ xem xét' : 'Kỳ sản lượng';
  return <div className="out-page">
    <OutputHeader title={manager ? managerTitle : 'Chuẩn bị khóa kỳ'}
      trail={manager ? managerTitle : 'Chuẩn bị khóa kỳ'}
      subtitle={reviewing ? 'Các bảng tổng hợp được chuyển đến trong phạm vi quản lý.' : 'Đối chiếu sản lượng theo từng hợp đồng và kỳ ghi nhận.'}
      actions={!manager && <ButtonLink to={ROUTES.outputs} variant="secondary">Về danh sách</ButtonLink>} />
    <RequestState {...query} />
    {!query.pending && !query.error && query.result && <Panel title={reviewing ? 'Bảng tổng hợp chờ xem xét' : 'Kỳ sản lượng'}>
      <div className="out-grid out-grid--three">
        <ChoiceField label="Trạng thái kỳ" value={filter?.id ?? ''} choices={STATUS_FILTERS} all="Tất cả trạng thái"
          onChange={id => setParams({ 'trang-thai': id || 'all' }, { replace: true })} />
      </div>
      {periods.length ? <div className="out-table-wrap"><table className="out-table">
        <thead><tr><th>Hợp đồng</th><th>Khách hàng</th><th>Kỳ</th>{manager && <><th>Người chuyển</th><th>Thời gian chuyển</th></>}<th>Trạng thái</th></tr></thead>
        <tbody>{periods.map(period => <tr key={period.id} className="data-table__row--clickable" onClick={openPrimaryRowLink}>
          <td><Link to={ROUTES.outputPeriod(period.id)}>{period.contractCode}</Link></td><td>{period.customer}</td><td>{formatPeriod(period.billingPeriod)}</td>
          {manager && <><td>{period.submittedBy ?? '—'}</td><td>{outputDate(period.submittedAt)}</td></>}
          <td><PeriodBadge status={period.status} /></td>
        </tr>)}</tbody>
      </table></div> : <p>{filter ? 'Không có kỳ sản lượng ở trạng thái đã chọn.' : 'Chưa có kỳ sản lượng trong phạm vi được cấp.'}</p>}
    </Panel>}
  </div>;
}
import { openPrimaryRowLink } from '@/components/data-table/rowNavigation';
