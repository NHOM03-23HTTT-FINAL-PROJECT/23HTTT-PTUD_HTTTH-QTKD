import { Icon } from '@/components/icon/Icon';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import './ApprovalTimeline.css';

type TimelineStep = {
  id: string;
  label: string;
  state: 'waiting' | 'pending-accept' | 'reviewing' | 'unassigned' | 'done' | 'stopped' | 'skipped';
  badge: { label: string; tone?: BadgeTone };
  meta?: string;
  comment?: string;
};

export function ApprovalTimeline({ steps, compact }: { steps: TimelineStep[]; compact?: boolean }) {
  return (
    <ol className={compact ? 'contract-steps contract-steps--compact' : 'contract-steps'}>
      {steps.map((step, index) => (
        <li key={step.id} className={`contract-steps__item contract-steps__item--${step.state}`}>
          <span className="contract-steps__marker" aria-hidden="true">
            {step.state === 'done' ? <Icon name="check" size={14} /> : index + 1}
          </span>
          <div className="contract-steps__body">
            <div className="contract-steps__head"><strong>{step.label}</strong><StatusBadge {...step.badge} /></div>
            {step.meta && <span className="contract-steps__meta">{step.meta}</span>}
            {step.comment && <p className="contract-steps__comment">{step.comment}</p>}
          </div>
        </li>
      ))}
    </ol>
  );
}
