import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { outputsApi } from '../api/outputsApi';
import { useOutputRequest } from '../hooks/useOutputRequest';
import type { LockedVersion } from '../types/unlock';
import { RequestState } from './OutputLayout';
import { paymentStatus } from './OutputUnlockParts';

export function OutputHistoryPaymentDialog({ period, version, line, statement, title, onClose }: {
  period: string; version: LockedVersion; line: string; statement: string; title?: string; onClose: (refresh: boolean) => void;
}) {
  const query = useOutputRequest(signal => outputsApi.historyPayment(period, version.id, statement, line, signal),
    `${period}:${version.id}:${line}:${statement}`);
  const restricted = query.status === 403 || query.status === 404;
  const failed = Boolean(query.error) && !restricted;
  const close = () => onClose(restricted);
  const result = query.result;
  const selectedRevision = `v${version.revision}`;
  const usedRevision = result?.payment.revision ?? version.revision;

  return <Dialog className="out-s3-dialog out-s3-payment-dialog" width={560} hideCloseButton initialFocus="first"
    title="Tham chiếu bảng thanh toán" description={[title, `Đang đối chiếu ${selectedRevision}`].filter(Boolean).join(' · ')}
    onClose={close} actions={<>
      <Button variant="secondary" onClick={close}>Đóng</Button>
      {failed && <Button onClick={query.retry}>Thử lại</Button>}
    </>}>
    {query.pending && <RequestState pending />}
    {restricted && <Alert tone="warning" title="Bạn không còn quyền xem bảng này">
      Kết quả có thể đã thay đổi kể từ lúc mở lịch sử.
    </Alert>}
    {failed && <Alert tone="danger" title="Chưa tải được tham chiếu bảng thanh toán">
      Phiên bản {selectedRevision} đang tra cứu được giữ nguyên.
    </Alert>}
    {result && <>
      <dl className="out-s3-payment-facts">
        <div className="out-s3-span"><dt>Mã định danh</dt><dd>{result.payment.id}</dd></div>
        <div><dt>Trạng thái</dt><dd>{paymentStatus(result.payment.status)}</dd></div>
        <div><dt>Phiên bản đã dùng</dt><dd>v{usedRevision}</dd></div>
        <div><dt>Phiên bản hiện hành</dt><dd>v{result.currentRevision}</dd></div>
      </dl>
      {usedRevision !== result.currentRevision && <Alert tone="warning" title="Bảng thanh toán sử dụng phiên bản cũ">
        Bảng đã dùng v{usedRevision}. Phiên bản hiện hành của kỳ là v{result.currentRevision}.
      </Alert>}
    </>}
  </Dialog>;
}
