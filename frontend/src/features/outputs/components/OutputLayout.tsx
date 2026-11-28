import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { ROUTES } from '@/constants/routes';
import './outputs.css';

export function OutputHeader({ title, subtitle, actions, trail = 'Tra cứu' }: {
  title: string; subtitle?: string; actions?: ReactNode; trail?: string;
}) {
  return <header className="out-header">
    <nav aria-label="Đường dẫn"><Link to={ROUTES.outputs}>Sản lượng</Link> / {trail}</nav>
    <div className="out-heading">
      <div><h1>{title}</h1>{subtitle && <p>{subtitle}</p>}</div>
      {actions && <div className="out-actions">{actions}</div>}
    </div>
  </header>;
}

export function Panel({ title, children }: { title: ReactNode; children: ReactNode }) {
  return <section className="out-panel"><h2>{title}</h2>{children}</section>;
}

export function Notice({ children, tone = 'info' }: { children: ReactNode; tone?: 'info' | 'warning' | 'danger' | 'success' }) {
  return <div className={`out-notice out-notice--${tone}`} role={tone === 'danger' ? 'alert' : 'status'}>{children}</div>;
}

export function RequestState({ pending, error, retry }: { pending?: boolean; error?: string; retry?: () => void }) {
  if (pending) return <p role="status">Đang tải dữ liệu…</p>;
  if (!error) return null;
  return <Notice tone="danger">{error} {retry && <Button variant="secondary" onClick={retry}>Thử lại</Button>}</Notice>;
}

export function Facts({ values }: { values: [string, ReactNode][] }) {
  return <dl className="out-facts">{values.map(([name, value]) => <div key={name}><dt>{name}</dt><dd>{value ?? '—'}</dd></div>)}</dl>;
}
