import { useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { ButtonLink } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { outputsApi } from '../api/outputsApi';
import { OutputHeader, RequestState } from '../components/OutputLayout';
import { OutputHistoryPaymentDialog } from '../components/OutputHistoryPaymentDialog';
import { DownloadOutputFile, PaymentReferences, S3Card, S3Table, UnlockLines, VersionTable } from '../components/OutputUnlockParts';
import { useOutputRequest } from '../hooks/useOutputRequest';
import type { HistoryIndex } from '../types/unlock';
import { outputError } from '../utils/outputErrors';
import { formatPeriod, outputDate } from '../utils/outputFormat';
import {
  canOpenLiveOutputLine,
  isAccountingOutputViewer,
  resolveHistoryVersionId,
  resolveSelectedHistoryVersion,
} from '../utils/outputHistoryView';

export function OutputHistoryPage() {
  const id = useParams().id ?? '';
  const [params] = useSearchParams();
  const line = params.get('line') ?? '';
  const index = useOutputRequest(() => outputsApi.history(id, line), `${id}:${line}`);
  return <div className="out-page out-s3">
    {index.result ? <HistoryWorkspace key={id} period={id} line={line} index={index.result} /> : <>
      <OutputHeader title="Lịch sử điều chỉnh và phiên bản" trail="Kỳ sản lượng / Lịch sử điều chỉnh và phiên bản" />
      {index.status === 403 || index.status === 404
        ? <Alert tone="warning" title="Bạn không có quyền xem lịch sử điều chỉnh của kỳ này">
          Liên hệ Trưởng phòng Khai thác nếu cần đối chiếu số liệu.
        </Alert>
        : <RequestState {...index} />}
    </>}
  </div>;
}

function HistoryWorkspace({ period, line, index }: { period: string; line: string; index: HistoryIndex }) {
  const [params, setParams] = useSearchParams();
  const { user } = useAuth();
  const [fileError, setFileError] = useState('');
  const [paymentSelection, setPaymentSelection] = useState<{ version: string; line: string; id: string }>();
  const accountant = isAccountingOutputViewer(user?.roles);
  const rawVersion = params.get('version');
  const version = resolveSelectedHistoryVersion(rawVersion, index.latestVersionId, accountant);
  const versionId = resolveHistoryVersionId(rawVersion, index.latestVersionId, accountant);
  const canOpenLiveLine = canOpenLiveOutputLine(line, index.status, accountant);
  const details = useOutputRequest(() => outputsApi.versionDetail(period, versionId, line), `${period}:${version}:${line}`);
  const current = index.versions.find(v => v.id === index.latestVersionId);
  const firstVersionId = index.versions.at(-1)?.id;
  const selectVersion = (id: string) => setParams(previous => {
    const next = new URLSearchParams(previous);
    next.set('version', id);
    return next;
  });
  const data = details.result;
  const emptyAccountantJournal = accountant && data?.changes.length === 0;
  const info = (data ?? details.previousResult)?.lines.find(item => item.periodId === period);
  const code = info ? `${info.contractCode} · Kỳ ${formatPeriod(info.billingPeriod)}` : undefined;
  const requestedLine = data?.lines.find(item => item.id === line) ?? (data?.lines.length === 1 ? data.lines[0] : undefined);
  const chooseLine = (id: string) => setParams(previous => {
    const next = new URLSearchParams(previous);
    if (id) next.set('line', id);
    else next.delete('line');
    return next;
  });

  return <div className="out-s3-workspace">
    <OutputHeader title="Lịch sử điều chỉnh và phiên bản" subtitle={[code, info?.customer].filter(Boolean).join(' · ')}
      badge={index.status === 'Locked' && current && <StatusBadge tone="success" label={`Đã khóa · phiên bản ${current.revision}`} />}
      trail={<>Kỳ sản lượng / {code && `${code} / `}Lịch sử điều chỉnh và phiên bản</>}
      actions={<ButtonLink variant="secondary" to={canOpenLiveLine ? ROUTES.outputDetail(line) : ROUTES.outputPeriod(period)}>
        {canOpenLiveLine ? 'Về chi tiết bản ghi' : 'Về chi tiết kỳ'}
      </ButtonLink>} />
    {index.status !== 'Locked' && <Alert tone="warning" title="Số liệu đang xử lý, chưa chốt để thanh toán">
      {index.status === 'Adjusting' ? 'Kỳ đang điều chỉnh sau mở khóa đặc biệt.' : 'Kỳ đang mở.'} Số liệu đang xử lý chưa chốt để thanh toán.
      {current && ` Phiên bản đã khóa gần nhất là v${current.revision}.`}
    </Alert>}
    <S3Card title="Các phiên bản đã chốt" subtitle="Theo thời điểm khóa · chọn một phiên bản để đối chiếu">
      {!index.versions.length && <div className="out-s3-card__body"><p>Chưa có phiên bản chốt.</p></div>}
      {index.versions.length > 0 && <VersionTable versions={index.versions} current={index.latestVersionId} selected={version}
        onSelect={selectVersion} basis={item => {
          if (item.relockRequestCode) return `Khóa lại sau ${item.relockRequestCode}`;
          if (item.isRelock) return 'Khóa lại sau điều chỉnh';
          return item.id === firstVersionId ? 'Khóa kỳ lần đầu' : 'Khóa kỳ';
        }} />}
      {index.status !== 'Locked' && !accountant && <div className="out-s3-card__footer"><label className="out-s3-working-choice">
        <input className="out-s3-choice" type="radio" name="output-version" checked={!versionId}
          onChange={() => selectVersion('working')} /> Số liệu đang xử lý
      </label></div>}
    </S3Card>
    {details.error ? <Alert tone="danger" title={`Không tải được nhật ký điều chỉnh${index.versions.find(v => v.id === versionId) ? ` của phiên bản v${index.versions.find(v => v.id === versionId)?.revision}` : ''}`}
      action={<button onClick={details.retry}>Thử lại</button>}>Phiên bản đang tra cứu được giữ nguyên. {details.error}</Alert>
      : <RequestState pending={details.pending} />}
    {fileError && <Alert tone="danger" title={fileError} />}
    {data && <>
      <S3Card title={`Nhật ký điều chỉnh${!emptyAccountantJournal && requestedLine?.code ? ` · ${requestedLine.code}` : ''}`}
        subtitle={emptyAccountantJournal ? undefined : 'Giá trị trước/sau theo từng lần sửa'}
        action={!line && data.lines.length > 1 ? <select aria-label="Lọc theo bản ghi" value="" onChange={event => chooseLine(event.target.value)}>
          <option value="">Chọn bản ghi</option>
          {data.lines.map(item => <option key={item.id} value={item.id}>{item.code ?? item.service}</option>)}
        </select> : line ? <Link to={ROUTES.outputHistory(period, undefined, version)}>Xem cả kỳ</Link> : undefined}>
        {!data.changes.length ? <div className="out-s3-card__body"><p className={emptyAccountantJournal ? 'out-s3-history-empty' : undefined}>Chưa có lịch sử điều chỉnh ở phiên bản này.</p></div> : <S3Table>
          <thead><tr><th>Thời điểm</th><th>Người thực hiện</th><th>Trường</th><th className="out-s3-number">Trước</th>
            <th className="out-s3-number">Sau</th><th>Lý do · chứng từ</th><th>Căn cứ</th></tr></thead>
          <tbody>{data.changes.flatMap(change => {
            const entry = data.lines.find(l => l.id === change.lineId);
            const file = entry?.files.find(f => f.id === change.attachmentId);
            const request = data.requests.find(r => r.id === change.unlockId);
            const changes = Object.keys(change.after).filter(key => change.before?.[key] !== change.after[key]);
            return (changes.length ? changes : ['quantity']).map(field => <tr key={`${change.lineId}:${change.version}:${field}`}>
              <td>{outputDate(change.changedAt)}</td>
              <td>{change.changedBy}</td>
              <td>{snapshotFields[field] ?? field}{field === 'quantity' && entry?.unit ? ` (${entry.unit})` : ''}
                {!requestedLine && <small>{entry?.code ?? change.lineId}</small>}</td>
              <td className="out-s3-number">{snapshotValue(change.before?.[field])}</td>
              <td className="out-s3-number">{snapshotValue(change.after[field])}</td>
              <td>{change.reason}{file && <> · <DownloadOutputFile name={file.name} download={() => versionId
                ? outputsApi.historyEvidence(period, versionId, change.lineId, file) : outputsApi.download(change.lineId, file)}
                onError={failure => setFileError(outputError(failure))} /></>}</td>
              <td>{request ? <Link to={ROUTES.outputUnlock(request.id)}>{request.code}</Link> : change.unlockId ? 'Có hồ sơ mở khóa' : '—'}</td>
            </tr>);
          })}</tbody>
        </S3Table>}
      </S3Card>
      {data.version && <S3Card title={`Bảng thanh toán đã dùng phiên bản v${data.version.revision}`}>
        {data.paymentsRestricted ? <div className="out-s3-card__body"><p>Thông tin bảng thanh toán được giới hạn theo quyền.</p></div>
          : <PaymentReferences payments={data.payments} lines={data.lines} currentRevision={current?.revision}
            onOpen={payment => setPaymentSelection({ version: versionId, line, id: payment.id })} />}
      </S3Card>}
      {data.lines.length > 0 && <details className="out-s3-history-details">
        <summary>{data.version ? `Sản lượng đã chốt v${data.version.revision}` : 'Sản lượng đang xử lý'}</summary>
        <UnlockLines lines={data.lines} evidence={(item, file) => <DownloadOutputFile key={file.id} name={file.name}
          download={() => versionId ? outputsApi.historyEvidence(period, versionId, item.id, file) : outputsApi.download(item.id, file)}
          onError={failure => setFileError(outputError(failure))} />} />
      </details>}
    </>}
    {data?.version && paymentSelection?.version === versionId && paymentSelection.line === line &&
      <OutputHistoryPaymentDialog period={period} version={data.version} line={line} statement={paymentSelection.id} title={code}
        onClose={refresh => { setPaymentSelection(undefined); if (refresh) details.retry(); }} />}
  </div>;
}

const snapshotFields: Record<string, string> = {
  quantity: 'Số lượng', unit: 'Đơn vị tính', serviceId: 'Dịch vụ', areaId: 'Khu vực',
  areaCodeSnapshot: 'Mã khu vực', areaNameSnapshot: 'Tên khu vực', performedAt: 'Ngày thực hiện',
  confirmationStatus: 'Trạng thái xác nhận', confirmedBy: 'Người xác nhận', confirmedAt: 'Thời điểm xác nhận',
  areaSourceId: 'Nguồn khu vực', areaSourceRevision: 'Phiên bản nguồn',
};
const snapshotValue = (value: unknown) => value == null ? '—' : String(value);
