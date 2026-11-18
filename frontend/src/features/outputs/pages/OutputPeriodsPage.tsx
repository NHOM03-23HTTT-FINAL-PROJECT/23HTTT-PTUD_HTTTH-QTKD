import { Link } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { ButtonLink } from '@/components/button/Button';
import { ROUTES } from '@/constants/routes';
import { outputsApi } from '../api/outputsApi';
import { OutputHeader, Panel, RequestState } from '../components/OutputLayout';
import { PeriodBadge } from '../components/OutputStatus';
import { useOutputRequest } from '../hooks/useOutputRequest';
import { formatPeriod, outputDate } from '../utils/outputFormat';

export function OutputPeriodsPage() {
  const { user } = useAuth();
  const manager = user?.permissions.has('outputs.lock');
  const query = useOutputRequest(outputsApi.periods);
  const periods = query.result?.filter(period => !manager || period.status === 'Confirmed') ?? [];
  return <div className="out-page">
    <OutputHeader title={manager ? 'Kỳ chờ xem xét' : 'Chuẩn bị khóa kỳ'}
      trail={manager ? 'Kỳ chờ xem xét' : 'Chuẩn bị khóa kỳ'}
      subtitle={manager ? 'Các bảng tổng hợp được chuyển đến trong phạm vi quản lý.' : 'Đối chiếu sản lượng theo từng hợp đồng và kỳ ghi nhận.'}
      actions={!manager && <ButtonLink to={ROUTES.outputs} variant="secondary">Về danh sách</ButtonLink>} />
    <RequestState {...query} />
    {!query.pending && !query.error && query.result && <Panel title={manager ? 'Bảng tổng hợp chờ xem xét' : 'Kỳ sản lượng'}>
      {periods.length ? <div className="out-table-wrap"><table className="out-table">
        <thead><tr><th>Kỳ / Hợp đồng</th><th>Khách hàng</th>{manager && <><th>Người chuyển</th><th>Thời gian chuyển</th></>}<th>Trạng thái</th><th>Thao tác</th></tr></thead>
        <tbody>{periods.map(period => <tr key={period.id}>
          <td>{formatPeriod(period.billingPeriod)}<small>{period.contractCode}</small></td><td>{period.customer}</td>
          {manager && <><td>{period.submittedBy ?? '—'}</td><td>{outputDate(period.submittedAt)}</td></>}
          <td><PeriodBadge status={period.status} /></td><td><Link to={ROUTES.outputPeriod(period.id)}>{manager ? 'Xem xét' : 'Xem kỳ'}</Link></td>
        </tr>)}</tbody>
      </table></div> : <p>Chưa có kỳ sản lượng trong phạm vi được cấp.</p>}
    </Panel>}
  </div>;
}
