import { Link } from 'react-router-dom';
import { ButtonLink } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { ROUTES } from '@/constants/routes';
import { outputsApi } from '../api/outputsApi';
import { useOutputRequest } from '../hooks/useOutputRequest';
import type { UnlockSummary } from '../types/unlock';
import { formatPeriod, outputDate } from '../utils/outputFormat';
import { RequestState } from './OutputLayout';
import { paymentStatus, S3Card, S3Table, UnlockBadge } from './OutputUnlockParts';

export function OutputUnlockQueueTable({ requests }: { requests: UnlockSummary[] }) {
  return <S3Table className="out-s3-unlock-queue">
    <colgroup><col /><col /><col /><col /><col /><col /></colgroup>
    <thead><tr><th>Mã đề nghị</th><th>Hợp đồng · kỳ</th><th>Phạm vi</th><th>Ảnh hưởng thanh toán</th><th>Trình lúc</th><th>Trạng thái</th></tr></thead>
    <tbody>{requests.map(request => {
      const item = request.queue;
      return <tr key={request.id}>
        <td><Link className="out-s3-queue-code" to={ROUTES.outputUnlock(request.id)}>{request.code}</Link></td>
        <td>{request.contract} · {formatPeriod(request.period)}{item?.customer && <small>{item.customer}</small>}</td>
        <td>{item ? `${item.lineCount} bản ghi · ${item.scope}` : '—'}</td>
        <td className="out-s3-id">{item ? item.payments.map(pay => `${pay.id} (${paymentStatus(pay.status)})`).join(', ') || 'Chưa có bảng thanh toán' : '—'}</td>
        <td>{outputDate(request.submittedAt)}</td>
        <td><UnlockBadge status={request.status} /></td>
      </tr>;
    })}</tbody>
  </S3Table>;
}

export function OutputUnlockQueueCard() {
  const query = useOutputRequest(signal => outputsApi.unlockRequests('', '', 'Pending', signal), 'board-unlock-pending');
  const requests = query.result ?? [];
  return <div className="out-s3">
    <S3Card title="Đề nghị mở khóa chờ phê duyệt">
      {query.pending && <div className="out-s3-card__body"><RequestState pending /></div>}
      {query.error && <div className="out-s3-card__body"><Alert tone="danger" title="Chưa tải được đề nghị mở khóa"
        action={<button type="button" onClick={query.retry}>Thử lại</button>}>
        Thử lại để cập nhật danh sách.
      </Alert></div>}
      {query.result && (requests.length ? <>
        <OutputUnlockQueueTable requests={requests} />
        <div className="out-s3-queue-footer"><ButtonLink variant="secondary" to={ROUTES.outputUnlocks}>Xem tất cả đề nghị</ButtonLink></div>
      </> : <div className="out-s3-card__body out-s3-queue-empty"><p>Chưa có đề nghị mở khóa nào chờ bạn xem xét.</p></div>)}
    </S3Card>
  </div>;
}
