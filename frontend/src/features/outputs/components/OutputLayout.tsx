import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { ROUTES } from '@/constants/routes';
import { ContractCrumbs } from '@/features/contracts/components/ContractOrigin';
import './outputs.css';

export function OutputHeader({ title, actions, badge, trail = 'Tra cứu', contract, embedded = false }: {
  title: string; actions?: ReactNode; badge?: ReactNode; trail?: ReactNode; contract?: string; embedded?: boolean;
}) {
  return <header className="out-header">
    {!embedded && <nav aria-label="Đường dẫn">{contract
      ? <><ContractCrumbs code={contract} separator={<> / </>} />{trail}</>
      : <><Link to={ROUTES.outputs}>Sản lượng</Link> / {trail}</>}</nav>}
    <div className="out-heading">
      <div><div className={badge ? 'out-title-line' : undefined}>{embedded ? <h3>{title}</h3> : <h1>{title}</h1>}{badge}</div></div>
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
