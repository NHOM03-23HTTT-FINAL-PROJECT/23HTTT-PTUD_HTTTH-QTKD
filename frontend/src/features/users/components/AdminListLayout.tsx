import { useCallback, type ReactNode } from 'react';
import { useAuth, type CurrentUser } from '@/app/providers/AuthProvider';
import { WorkspaceNotices, useWorkspaceData } from '@/features/dashboard/components/WorkQueue';
import '@/features/contracts/pages/Contracts.css';

type Props<T> = {
  title: string;
  subtitle: string;
  load: (signal: AbortSignal) => Promise<T>;
  children: (data: T) => ReactNode;
};

function Content<T>({ user, load, children }: { user: CurrentUser } & Pick<Props<T>, 'load' | 'children'>) {
  const { state, reload } = useWorkspaceData(user, load);
  return (
    <>
      <WorkspaceNotices state={state} onRetry={reload} />
      {state.kind === 'ready' && children(state.data)}
    </>
  );
}

/** Khung chung cho các danh sách chỉ xem của Quản trị hệ thống. */
export function AdminListLayout<T>({ title, subtitle, load, children }: Props<T>) {
  const { user } = useAuth();
  const stableLoad = useCallback(load, []); // eslint-disable-line react-hooks/exhaustive-deps
  return (
    <>
      <nav className="breadcrumb" aria-label="Đường dẫn"><span>Quản trị</span><span className="breadcrumb__separator">/</span><span className="breadcrumb__current" aria-current="page">{title}</span></nav>
      <div className="page-header"><div className="page-header__title"><h1>{title}</h1><p>{subtitle}</p></div></div>
      {user && <Content user={user} load={stableLoad}>{children}</Content>}
    </>
  );
}
