import { useState, type ComponentProps, type ReactNode } from 'react';
import { ApprovalTimeline } from './ApprovalTimeline';
import { Dialog } from './Dialog';
import { Button } from '@/components/button/Button';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { formatDateTime } from '@/utils/format';
import './ApprovalProgressCard.css';

export type ApprovalProgressRound = {
  id: string;
  label: string;
  version: string | number;
  by: string;
  at: string;
  badge: { label: string; tone?: BadgeTone };
  steps: ComponentProps<typeof ApprovalTimeline>['steps'];
  snapshot?: ReactNode;
};

export function ApprovalProgressCard({ rounds, refresh, updatedAt }: {
  rounds: ApprovalProgressRound[]; refresh?: () => void; updatedAt?: string;
}) {
  const [selected, setSelected] = useState<string>();
  const latest = rounds[0];
  const selectedRound = rounds.find(round => round.id === selected);
  const facts = (round: ApprovalProgressRound) => <dl className="price-progress__facts">
    <div><dt>Người trình</dt><dd>{round.by || '—'}</dd></div>
    <div><dt>Thời điểm trình</dt><dd>{formatDateTime(round.at)}</dd></div>
  </dl>;
  const snapshot = (round: ApprovalProgressRound) => <>
    <dl className="price-progress__facts"><div><dt>Phiên bản nội dung</dt><dd>{round.version}</dd></div></dl>
    {round.snapshot ?? <p>Bản nội dung đã trình chưa khả dụng trong màn hình này.</p>}
  </>;
  return <section className="side-card approval-progress">
    <div className="price-progress__heading"><h2 className="side-card__title">Tiến độ phê duyệt</h2>
      {refresh && <Button variant="ghost" className="btn--icon" aria-label="Làm mới tiến độ" onClick={refresh}><Icon name="refresh" size={16} /></Button>}
    </div>
    {!latest ? <p>Chưa trình duyệt.</p> : <>
      <div className="price-progress__group">
        <div className="price-progress__heading"><strong>{latest.label}</strong><StatusBadge {...latest.badge} /></div>
        {facts(latest)}
      </div>
      <div className="price-progress__group">
        <div className="price-progress__heading"><strong>Quy trình phê duyệt</strong>
          <span>{latest.steps.filter(step => step.state === 'done').length}/{latest.steps.length} bước hoàn tất</span></div>
        <ApprovalTimeline compact steps={latest.steps.map(step => ({ ...step, comment: undefined }))} />
      </div>
      <details className="price-progress__disclosure">
        <summary><Icon name="file" size={16} /><strong>Nội dung đã trình</strong><span>Phiên bản {latest.version}</span><Icon name="chevron" size={16} /></summary>
        {snapshot(latest)}
        {latest.snapshot && <Button variant="ghost" onClick={() => setSelected(latest.id)}>Xem toàn bộ nội dung</Button>}
      </details>
      <details className="price-progress__disclosure">
        <summary><Icon name="history" size={16} /><strong>Lịch sử trình duyệt</strong><span>{rounds.length} lượt</span><Icon name="chevron" size={16} /></summary>
        {rounds.map(round => <details className="price-progress__disclosure" key={round.id}>
          <summary><strong>{round.label}<small>{formatDateTime(round.at)}</small></strong><StatusBadge {...round.badge} /><Icon name="chevron" size={16} /></summary>
          {facts(round)}
          <h3>Kết quả xử lý</h3>
          <ApprovalTimeline compact steps={round.steps} />
          {round.snapshot && <Button variant="ghost" onClick={() => setSelected(round.id)}>Xem nội dung đã trình</Button>}
        </details>)}
      </details>
    </>}
    {updatedAt && <div className="price-progress__updated"><span>Cập nhật lần cuối</span><time dateTime={updatedAt}>{formatDateTime(updatedAt)}</time></div>}
    {selectedRound && <Dialog title="Nội dung đã trình" description={selectedRound.label} width={900} role="dialog"
      className="approval-progress-dialog" onClose={() => setSelected(undefined)}
      actions={<Button variant="secondary" onClick={() => setSelected(undefined)}>Đóng</Button>}>
      <div className="price-progress__snapshot approval-progress-dialog__body">{facts(selectedRound)}{snapshot(selectedRound)}</div>
    </Dialog>}
  </section>;
}
