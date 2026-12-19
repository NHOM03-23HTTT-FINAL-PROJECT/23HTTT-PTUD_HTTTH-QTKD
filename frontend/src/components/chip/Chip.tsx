import type { ReactNode } from 'react';
import { Icon } from '@/components/icon/Icon';
import './Chip.css';

type ChipProps = {
  label: string;
  onRemove?: () => void;
};

export function Chip({ label, onRemove }: ChipProps) {
  if (!onRemove) return <span className="chip" title={label}>{label}</span>;
  return (
    <button type="button" className="chip chip--removable" title={label} aria-label={`Bỏ điều kiện ${label}`} onClick={onRemove}>
      <span className="chip__label">{label}</span>
      <Icon name="x" size={12} />
    </button>
  );
}

export function ChipList({ children }: { children: ReactNode }) {
  return <span className="chip-list">{children}</span>;
}
