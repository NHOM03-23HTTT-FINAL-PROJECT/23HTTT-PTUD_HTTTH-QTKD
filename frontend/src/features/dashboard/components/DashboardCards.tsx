import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { ButtonLink } from '@/components/button/Button';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import type {
  ActivityItem,
  AreaTreeNode,
  ContractProgress,
  HeaderActions,
  PendingTasks,
  PendingRecord,
  QuickLink,
  StatItem,
  WorkflowStep,
} from '../types/dashboard';
import './DashboardCards.css';

export function DashboardHeader({
  name,
  greeting,
  actions,
  customActions,
  meta,
}: {
  name: string;
  greeting: string;
  actions?: HeaderActions;
  customActions?: ReactNode;
  meta?: string;
}) {
  return (
    <div className="dash-header">
      <div className="dash-header__greeting">
        <h1 className="dash-header__title">Xin chào, {name}</h1>
        {meta && <p className="dash-header__meta">{meta}</p>}
        <p className="dash-header__subtitle">{greeting}</p>
      </div>
      {customActions ? (
        <div className="dash-header__actions">{customActions}</div>
      ) : actions && (actions.secondary || actions.primary) ? (
        <div className="dash-header__actions">
          {actions.secondary && (
            <ButtonLink to={actions.secondary.to} variant="secondary">
              {actions.secondary.label}
            </ButtonLink>
          )}
          {actions.primary && <ButtonLink to={actions.primary.to}>{actions.primary.label}</ButtonLink>}
        </div>
      ) : null}
    </div>
  );
}

/** Khối "Hồ sơ chờ tôi xử lý" kèm số thông báo chưa đọc lấy từ hộp thư thật (UC-CHUNG-05); null khi chưa tải xong. */
export function PendingTasksCard({ pending, unread, onOpenNotifications }: {
  pending: PendingTasks;
  unread?: number | null;
  /** Mở bảng thông báo trên Topbar (UC-CHUNG-05 trigger từ trang làm việc). */
  onOpenNotifications?: () => void;
}) {
  const total = pending.items.reduce((sum, item) => sum + item.count, 0);

  return (
    <section className="card pending-card" aria-label="Hồ sơ chờ tôi xử lý">
      <span className="icon-box icon-box--sm">
        <Icon name="inbox" />
      </span>
      <div className="pending-card__title">
        <p className="pending-card__heading">Hồ sơ chờ tôi xử lý</p>
        <p className="pending-card__count">{total > 0 ? `${total} việc cần xử lý` : 'Không có việc cần xử lý'}</p>
      </div>
      <div className="pending-card__items">
        {pending.items.length > 0
          ? pending.items.map((item) => (
              <span key={item.label} className="pending-card__chip">
                <strong>{item.count}</strong>
                {item.label}
              </span>
            ))
          : pending.emptyText && <p className="pending-card__empty">{pending.emptyText}</p>}
      </div>
      {onOpenNotifications ? (
        <button type="button" className="pending-card__unread" data-notification-trigger onClick={onOpenNotifications}>
          <Icon name="bell" />
          {unread == null ? 'Thông báo' : `${unread} thông báo chưa đọc`}
        </button>
      ) : (
        <span className="pending-card__unread">
          <Icon name="bell" />
          {unread == null ? 'Thông báo' : `${unread} thông báo chưa đọc`}
        </span>
      )}
      {pending.viewAllTo && (
        <ButtonLink to={pending.viewAllTo} variant="ghost">
          Xem tất cả
        </ButtonLink>
      )}
    </section>
  );
}

/** Stat Card theo component Figma 1:212. */
export function StatGrid({ stats, compact = false }: { stats: StatItem[]; compact?: boolean }) {
  if (stats.length === 0) return null;
  return (
    <div className={compact ? 'stat-grid stat-grid--2' : stats.length === 5 ? 'stat-grid stat-grid--5' : stats.length === 3 ? 'stat-grid stat-grid--3' : 'stat-grid'}>
      {stats.map((stat) => {
        const content = (
          <>
          <div className="stat-card__text">
            <p className="stat-card__label">{stat.label}</p>
            <p className="stat-card__value">{stat.value}</p>
            <p className="stat-card__hint">{stat.hint}</p>
          </div>
          <span className="icon-box icon-box--lg">
            <Icon name={stat.icon} />
          </span>
          </>
        );
        return stat.to ? (
          <Link key={stat.label} to={stat.to} className={stat.alert ? 'card stat-card stat-card--link stat-card--alert' : 'card stat-card stat-card--link'}>
            {content}
          </Link>
        ) : (
          <div key={stat.label} className={stat.alert ? 'card stat-card stat-card--alert' : 'card stat-card'}>
            {content}
          </div>
        );
      })}
    </div>
  );
}

export function PendingRecordsCard({
  records,
  unread,
  loading,
  error,
  onRetry,
  onOpenNotifications,
  subtitle = 'Hợp đồng nháp và yêu cầu chỉnh sửa, sắp xếp hồ sơ chờ lâu nhất trước',
  viewAllTo = `${ROUTES.contracts}?status=needs-action`,
}: {
  records: PendingRecord[];
  unread: number | null;
  loading: boolean;
  error: boolean;
  onRetry: () => void;
  onOpenNotifications: () => void;
  subtitle?: string;
  viewAllTo?: string;
}) {
  return (
    <section className="card pending-records" aria-label="Hồ sơ chờ tôi xử lý" aria-busy={loading}>
      <div className="pending-records__header">
        <div>
          <h2 className="card-title">Hồ sơ chờ tôi xử lý</h2>
          <p className="card-subtitle">{subtitle}</p>
        </div>
        <button type="button" className="pending-card__unread" data-notification-trigger onClick={onOpenNotifications}>
          <Icon name="bell" />
          {unread == null ? 'Thông báo' : `${unread} thông báo chưa đọc`}
        </button>
      </div>
      {error ? (
        <div className="pending-records__message">
          <strong>Không tải được dữ liệu</strong>
          <button type="button" className="btn btn--ghost" onClick={onRetry}>Tải lại</button>
        </div>
      ) : loading ? (
        <p className="pending-records__message">Đang tải hồ sơ…</p>
      ) : records.length === 0 ? (
        <p className="pending-records__message">Bạn không có hồ sơ chờ xử lý</p>
      ) : (
        <>
          <div className="pending-records__list">
            {records.map((record) => (
              <div className="pending-record" key={record.code}>
                <div className="pending-record__identity">
                  <span className="pending-record__kind">{record.kind}</span>
                  <Link to={record.to} className="cell-code">{record.code}</Link>
                  <span className="pending-record__title">{record.title}</span>
                </div>
                <StatusBadge label={record.status.label} tone={record.status.tone} />
                <span className="pending-record__waiting">
                  {record.meta ?? `${record.timeLabel ?? 'Cập nhật'} ${record.assignedAt} · chờ ${record.waitingDays} ngày`}
                </span>
                <ButtonLink to={record.to} variant="ghost">{record.actionLabel ?? 'Mở hồ sơ'}</ButtonLink>
              </div>
            ))}
          </div>
          <div className="pending-records__footer">
            <ButtonLink to={viewAllTo} variant="ghost">Xem tất cả</ButtonLink>
          </div>
        </>
      )}
    </section>
  );
}

/** Nút thông báo gọn đặt ở đầu trang (UC-CHUNG-05), thay cho dòng thông báo lặp trong từng khối. */
export function NotificationButton({ unread, onOpen }: { unread: number | null; onOpen: () => void }) {
  return (
    <button type="button" className="btn btn--secondary dash-bell" data-notification-trigger onClick={onOpen}>
      <Icon name="bell" />
      {unread == null ? 'Thông báo' : unread > 0 ? `${unread} chưa đọc` : 'Thông báo'}
    </button>
  );
}

export type QueueTab = { key: string; label: string; count: number | null; urgent?: boolean };

/**
 * Hàng đợi việc duy nhất của trang: các tab vừa là bộ đếm vừa là bộ lọc, thay cho thẻ chỉ số và danh sách trùng nhau.
 * Nội dung bảng do nơi gọi truyền vào; thẻ lo tiêu đề, tab, trạng thái đang tải, lỗi và trống.
 */
export function ActionQueueCard({
  title,
  subtitle,
  tabs,
  activeKey,
  onTabChange,
  status,
  onRetry,
  emptyText,
  empty,
  viewAllTo,
  children,
}: {
  title: string;
  subtitle?: string;
  tabs: QueueTab[];
  activeKey: string;
  onTabChange: (key: string) => void;
  status: 'loading' | 'error' | 'ready';
  onRetry: () => void;
  emptyText: string;
  empty: boolean;
  viewAllTo?: string;
  children: ReactNode;
}) {
  return (
    <section className="card table-card action-queue" aria-busy={status === 'loading'}>
      <div className="table-card__header">
        <div>
          <h2 className="card-title">{title}</h2>
          {subtitle && <p className="card-subtitle">{subtitle}</p>}
        </div>
        {viewAllTo && <ButtonLink to={viewAllTo} variant="ghost">Mở trang đầy đủ</ButtonLink>}
      </div>
      <div className="action-queue__tabs" role="tablist" aria-label={title}>
        {tabs.map((tab) => (
          <button
            key={tab.key}
            type="button"
            role="tab"
            aria-selected={tab.key === activeKey}
            className={`action-queue__tab${tab.key === activeKey ? ' action-queue__tab--active' : ''}`}
            onClick={() => onTabChange(tab.key)}
          >
            {tab.label}
            <span className={`action-queue__count${tab.urgent && (tab.count ?? 0) > 0 ? ' action-queue__count--urgent' : ''}`}>
              {tab.count ?? '…'}
            </span>
          </button>
        ))}
      </div>
      {status === 'error' ? (
        <div className="pending-records__message">
          <strong>Không tải được dữ liệu</strong>
          <button type="button" className="btn btn--ghost" onClick={onRetry}>Tải lại</button>
        </div>
      ) : status === 'loading' ? (
        <p className="pending-records__message">Đang tải…</p>
      ) : empty ? (
        <p className="pending-records__message">{emptyText}</p>
      ) : (
        children
      )}
    </section>
  );
}

type CardProps = {
  title: string;
  subtitle?: string;
  viewAllTo?: string;
  children: ReactNode;
  className?: string;
};

/** Thẻ có tiêu đề dùng cho bảng (Table/...) – phần thân không có lề để bảng tràn viền. */
export function TableCard({ title, subtitle, viewAllTo, children }: CardProps) {
  return (
    <section className="card table-card">
      <div className="table-card__header">
        <div>
          <h2 className="card-title">{title}</h2>
          {subtitle && <p className="card-subtitle">{subtitle}</p>}
        </div>
        {viewAllTo && (
          <ButtonLink to={viewAllTo} variant="ghost">
            Xem tất cả
          </ButtonLink>
        )}
      </div>
      {children}
    </section>
  );
}

/** Thẻ nội dung có lề 16px (Card/... ở cột phụ). */
export function PanelCard({ title, subtitle, children, className }: CardProps) {
  return (
    <section className={className ? `card panel-card ${className}` : 'card panel-card'}>
      <div className="panel-card__header">
        <h2 className="card-title">{title}</h2>
        {subtitle && <p className="card-subtitle">{subtitle}</p>}
      </div>
      {children}
    </section>
  );
}

export function QuickLinksCard({ links }: { links: QuickLink[] }) {
  return (
    <PanelCard title="Truy cập nhanh" className="quick-links">
      {links.map((link) => (
        <Link key={link.label} to={link.to} className="quick-link">
          <span className="icon-box icon-box--md">
            <Icon name={link.icon} />
          </span>
          <span className="quick-link__label">{link.label}</span>
          <Icon name="arrow-right" className="quick-link__arrow" />
        </Link>
      ))}
    </PanelCard>
  );
}

export function ProgressCard({ progress }: { progress: ContractProgress }) {
  return (
    <PanelCard title={`Tiến độ ${progress.code}`} subtitle={progress.customer} className="progress-card">
      {progress.steps.map((step, index) => (
        <div key={step.title} className="progress-step">
          <span className={`progress-step__number progress-step__number--${step.state}`}>{index + 1}</span>
          <div className="progress-step__text">
            <p className="progress-step__title">{step.title}</p>
            <p className="progress-step__meta">{step.meta}</p>
          </div>
          <StatusBadge label={step.badge.label} tone={step.badge.tone} />
        </div>
      ))}
    </PanelCard>
  );
}

export function ActivityCard({ title, subtitle, items }: { title: string; subtitle?: string; items: ActivityItem[] }) {
  return (
    <PanelCard title={title} subtitle={subtitle} className="activity-card">
      {items.map((item) => (
        <div key={item.title} className="activity-item">
          <span className={`activity-item__dot activity-item__dot--${item.tone}`} />
          <div className="activity-item__text">
            <p className="activity-item__title">{item.title}</p>
            <p className="activity-item__meta">{item.meta}</p>
          </div>
        </div>
      ))}
    </PanelCard>
  );
}

const TREE_ICON = ['building', 'layers', 'map-pin'] as const;

export function AreaTreeCard({
  nodes,
  counts,
}: {
  nodes: AreaTreeNode[];
  counts?: { level1: number; level2: number; level3: number };
}) {
  return (
    <PanelCard
      title="Sơ đồ phân cấp mặt bằng"
      subtitle={counts
        ? `Cảng ${counts.level1} · Bến/Bãi ${counts.level2} · Ô/Vị trí ${counts.level3}`
        : 'Cảng → Bến/Bãi → Ô/Vị trí'}
      className="area-tree"
    >
      {nodes.length === 0 ? (
        <p style={{ padding: '16px', color: 'var(--text-secondary)' }}>Chưa có khu vực nào trong hệ thống.</p>
      ) : (
        nodes.map((node) => (
          <div
            key={node.name}
            className={node.depth === 0 ? 'area-tree__node area-tree__node--root' : 'area-tree__node'}
            style={{ paddingLeft: node.depth * 22 }}
          >
            <Icon name={TREE_ICON[node.depth]} />
            <span className="area-tree__name">{node.name}</span>
            {node.badge && <StatusBadge label={node.badge.label} tone={node.badge.tone} />}
          </div>
        ))
      )}
    </PanelCard>
  );
}

export function WorkflowCard({
  title,
  version,
  steps,
  editTo,
}: {
  title: string;
  version: string;
  steps: WorkflowStep[];
  editTo: string;
}) {
  return (
    <PanelCard title={title} subtitle={version} className="workflow-card">
      <div>
        {steps.map((step, index) => (
          <div key={step.title} className="workflow-step">
            <div className="workflow-step__rail">
              <span className="workflow-step__number">{index + 1}</span>
              {index < steps.length - 1 && <span className="workflow-step__line" />}
            </div>
            <div className="workflow-step__text">
              <p className="progress-step__title">{step.title}</p>
              <p className="progress-step__meta">{step.description}</p>
            </div>
          </div>
        ))}
      </div>
      <div className="panel-card__footer">
        <ButtonLink to={editTo} variant="secondary">
          Chỉnh sửa cấu hình
        </ButtonLink>
      </div>
    </PanelCard>
  );
}
