import type { ReactNode, TableHTMLAttributes } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '@/components/feedback/Alert';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import type { Evidence, OutputLine } from '../types/output';
import type { LockedVersion, LockBlocker, PaymentReference } from '../types/unlock';
import { outputDate, outputQuantity } from '../utils/outputFormat';
import { Notice } from './OutputLayout';
import './outputSprint3.css';

const statuses: Record<string, string> = {
  Pending: 'Chờ phê duyệt', Approved: 'Đã chấp thuận', Rejected: 'Bị từ chối',
  Adjusting: 'Đang điều chỉnh', Completed: 'Đã khóa lại', Stale: 'Cần rà soát',
};

export function S3Card({ title, subtitle, action, body, children }: {
  title: string; subtitle?: string; action?: ReactNode; body?: boolean; children: ReactNode;
}) {
  return <section className="out-s3-card">
    <header className="out-s3-card__header"><div><h2>{title}</h2>{subtitle && <p>{subtitle}</p>}</div>{action}</header>
    {body ? <div className="out-s3-card__body">{children}</div> : children}
  </section>;
}

export function S3Table({ className, ...props }: TableHTMLAttributes<HTMLTableElement>) {
  return <div className="out-table-wrap"><table className={['out-s3-table', className].filter(Boolean).join(' ')} {...props} /></div>;
}

export function unlockStatus(status: string): { label: string; tone: BadgeTone } {
  return { label: statuses[status] ?? status,
    tone: status === 'Approved' || status === 'Completed' ? 'success' : status === 'Pending' ? 'info' :
      status === 'Adjusting' || status === 'Stale' || status === 'Rejected' ? 'warning' : 'neutral' };
}

export function UnlockBadge({ status }: { status: string }) {
  return <StatusBadge {...unlockStatus(status)} />;
}

export function UnlockLines({ lines, choices, evidence, selectionColumn }: {
  lines: OutputLine[];
  choices?: { selected: string[]; toggle: (id: string) => void };
  evidence?: (line: OutputLine, file: Evidence) => ReactNode;
  selectionColumn?: boolean;
}) {
  const showChoice = selectionColumn || Boolean(choices);
  return <S3Table>
    <thead><tr>{showChoice && <th aria-label="Chọn bản ghi" className="out-s3-choice-cell" />}<th>Mã sản lượng</th><th>Dịch vụ</th>
      <th>Ngày thực hiện</th><th>Khu vực</th><th className="out-s3-number">Số lượng</th><th>Chứng từ</th></tr></thead>
    <tbody>{lines.map(line => {
      const selected = choices?.selected.includes(line.id) ?? Boolean(selectionColumn);
      return <tr key={line.id} className={selected ? 'out-s3-row-selected' : undefined}>
        {showChoice && <td className="out-s3-choice-cell"><input type="checkbox" className="out-s3-choice"
          aria-label={line.code ?? line.service} checked={selected} disabled={!choices}
          onChange={() => choices?.toggle(line.id)} /></td>}
        <td className="out-s3-id">{choices ? <button type="button" className="out-s3-inline-action" onClick={() => choices.toggle(line.id)}>
          {line.code ?? line.id}</button> : line.code ?? line.id}</td>
        <td>{line.service}</td>
        <td>{outputDate(line.performedAt).split(' ')[0]}</td>
        <td>{line.areaCode ?? line.areaName ?? '—'}</td>
        <td className="out-s3-number">{outputQuantity(line.quantity, line.unit)}</td>
        <td>{line.files.length ? evidence ? line.files.map(f => evidence(line, f)) : line.files.map(f => f.name).join(', ') : line.sourceKey ?? '—'}</td>
      </tr>;
    })}</tbody>
  </S3Table>;
}

const paymentStates: Record<string, string> = {
  Draft: 'Nháp', Calculated: 'Đã tính', Reconciled: 'Đã đối soát', Submitted: 'Chờ phê duyệt', Approved: 'Đã duyệt',
  Signing: 'Đang ký', Signed: 'Đã ký', Issued: 'Đã phát hành', Rejected: 'Bị từ chối', Revision: 'Cần chỉnh sửa', Cancelled: 'Đã hủy',
};

export const paymentStatus = (status: string) => paymentStates[status] ?? status;

export function PaymentReferences({ payments, lines, currentRevision, impact, onOpen }: {
  payments: PaymentReference[]; lines: OutputLine[]; currentRevision?: number; impact?: ReactNode;
  onOpen?: (payment: PaymentReference) => void;
}) {
  const history = currentRevision !== undefined;
  if (!payments.length) return <div className="out-s3-card__body"><p>Chưa có bảng thanh toán dùng dữ liệu này.</p>{impact}</div>;
  return <S3Table>
    <thead><tr><th>Bảng thanh toán</th><th>{history ? 'Phiên bản đã dùng' : 'Phiên bản SL tham chiếu'}</th>
      {history && <th>Phiên bản hiện hành</th>}<th>Trạng thái</th>{!history && <th>Dòng liên quan</th>}
      {(history || impact) && <th>{history ? 'Đối chiếu' : 'Ảnh hưởng dự kiến'}</th>}</tr></thead>
    <tbody>{payments.map((payment, i) => <tr key={payment.id}>
      <td className="out-s3-id">{onOpen ? <button type="button" className="out-s3-inline-action out-s3-payment-link"
        aria-label={`Mở tham chiếu bảng thanh toán ${payment.id}`} onClick={() => onOpen(payment)}>{payment.id}</button> : payment.id}</td>
      <td>{payment.revision == null ? 'Chưa xác định' : `v${payment.revision}`}</td>
      {history && <td>v{currentRevision}</td>}
      <td><StatusBadge label={paymentStatus(payment.status)}
        tone={['Signed', 'Approved', 'Issued'].includes(payment.status) ? 'success' : 'neutral'} /></td>
      {history ? <td>{currentRevision !== payment.revision && <StatusBadge label="Cần đối chiếu với phiên bản đã dùng" tone="warning" />}</td>
        : <td>{lines.filter(l => payment.lineIds.includes(l.id)).map(l => `${l.service} · ${outputQuantity(l.quantity, l.unit)}`).join(', ') || '—'}</td>}
      {impact && i === 0 && <td rowSpan={payments.length} className="out-s3-payment-editor">{impact}</td>}
    </tr>)}</tbody>
  </S3Table>;
}

export function VersionTable({ versions, current, selected, onSelect, basis }: {
  versions: LockedVersion[]; current?: string | null; selected?: string; onSelect?: (id: string) => void;
  basis?: (version: LockedVersion) => string;
}) {
  return <S3Table>
    <thead><tr>{onSelect && <th className="out-s3-choice-cell" aria-label="Chọn phiên bản" />}<th>Phiên bản</th>
      <th>Chốt lúc</th><th>Người khóa</th><th>Căn cứ</th><th>Trạng thái</th></tr></thead>
    <tbody>{versions.map(version => {
      const latest = current === version.id;
      return <tr key={version.id}>
        {onSelect && <td className="out-s3-choice-cell"><input type="radio" className="out-s3-choice" name="output-version"
          aria-label={`v${version.revision} · ${!current ? 'Chưa xác định bản hiện hành' : latest ? 'Bản chốt gần nhất' : 'Phiên bản lịch sử'}`}
          checked={selected === version.id} onChange={() => onSelect(version.id)} /></td>}
        <td>v{version.revision}</td><td>{outputDate(version.lockedAt)}</td><td>{version.lockedBy}</td>
        <td>{basis?.(version) ?? '—'}</td><td><StatusBadge label={!current ? 'Chưa xác định' : latest ? 'Hiện hành' : 'Lịch sử'} tone={latest ? 'success' : 'neutral'} /></td>
      </tr>;
    })}</tbody>
  </S3Table>;
}

export const blockerReasons: Record<string, string> = {
  RECONCILIATION_OPEN: 'Còn yêu cầu đối soát đang mở',
  EVIDENCE_MISSING: 'Thiếu chứng từ',
  NOT_CONFIRMED: 'Chưa xác nhận',
  AREA_RECHECK_PENDING: 'Chờ tiếp nhận bản xác nhận lại từ khu vực',
};

export function ScopedRows({ before, after, baseRevision, blockers = [], selected, lineLink }: {
  before: OutputLine[]; after?: OutputLine[]; baseRevision?: number; blockers?: LockBlocker[]; selected?: string;
  lineLink?: (line: OutputLine) => string;
}) {
  return <S3Table>
    <thead><tr><th>Mã sản lượng</th><th>Dịch vụ</th><th className="out-s3-number">Trước{baseRevision != null && ` (v${baseRevision})`}</th>
      <th className="out-s3-number">Sau</th><th>Tình trạng</th></tr></thead>
    <tbody>{before.map(line => {
      const current = after?.find(item => item.id === line.id);
      const changed = current && current.version !== line.version;
      const blocked = blockers.filter(item => item.lineId === line.id);
      const link = lineLink?.(line) ?? ROUTES.outputDetail(line.id);
      return <tr key={line.id} className={blocked.length ? 'out-s3-row-error' : selected === line.id ? 'out-s3-row-selected' : undefined}>
        <td className="out-s3-id"><Link to={link}>{line.code ?? line.id}</Link></td><td>{line.service}</td>
        <td className="out-s3-number">{outputQuantity(line.quantity, line.unit)}</td>
        <td className="out-s3-number">{current ? outputQuantity(current.quantity, current.unit) : '—'}</td>
        <td>{blocked.length ? blocked.map(item => <StatusBadge key={item.reason} tone="danger" label={blockerReasons[item.reason] ?? item.reason} />)
          : <StatusBadge tone={changed || current?.status === 'Confirmed' ? 'success' : 'neutral'}
            label={changed ? 'Đã xác nhận lại' : current?.status === 'Confirmed' ? 'Không đổi · đã xác nhận' : 'Chưa điều chỉnh'} />}
          {current?.areaSourceId && current.areaCode && <small><Link to={`${ROUTES.areaDetail(current.areaCode)}?tab=san-luong&view=ban-giao`}>Xác nhận lại tại khu vực</Link></small>}
        </td>
      </tr>;
    })}</tbody>
  </S3Table>;
}

export function LockBlockers({ blockers, lines }: { blockers: LockBlocker[]; lines: OutputLine[] }) {
  if (!blockers.length) return null;
  const codes = new Map(lines.map(line => [line.id, line.code]));
  return <Notice tone="danger">
    <strong>Còn bản ghi chưa đủ điều kiện khóa</strong>
    <ul className="out-lock-issues">{blockers.map(blocker => <li key={`${blocker.lineId}:${blocker.reason}`}>
      <Link to={ROUTES.outputDetail(blocker.lineId)}>{codes.get(blocker.lineId) ?? blocker.lineId}</Link>
      {' · '}{blockerReasons[blocker.reason] ?? blocker.reason}
    </li>)}</ul>
  </Notice>;
}

export function OutputActionError({ message, children, tone = 'danger' }: { message: string; children?: ReactNode; tone?: 'danger' | 'warning' }) {
  return message ? <Alert tone={tone} title={message} action={children} /> : null;
}

export function DownloadOutputFile({ name, download, onError }: { name: string; download: () => Promise<void>; onError: (failure: unknown) => void }) {
  return <button type="button" className="out-s3-inline-action" onClick={() => { void download().catch(onError); }}>{name}</button>;
}
