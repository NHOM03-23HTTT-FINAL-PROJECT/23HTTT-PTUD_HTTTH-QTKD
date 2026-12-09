import { useEffect, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Alert } from '@/components/feedback/Alert';
import { InputField } from '@/components/form/InputField';
import { SelectField } from '@/components/form/SelectField';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { ApiError } from '@/lib/http/client';
import { formatDateTime } from '@/utils/format';
import {
  activityDashboardApi, type ActiveAccount, type ActivityAlert, type AdminActivity, type DepartmentActivity,
} from '../api/activityDashboardApi';
import { adminDashboardApi, type AdminDepartment } from '../api/adminDashboardApi';
import { PanelCard, StatGrid, TableCard } from '../components/DashboardCards';
import './ActivityDashboardPage.css';

const PRESETS = [{ label: 'Hôm nay', days: 1 }, { label: '7 ngày', days: 7 }, { label: '30 ngày', days: 30 }];
const DAY_MS = 24 * 60 * 60 * 1000;
const ALERT_BADGE: Record<ActivityAlert['type'], { label: string; tone: BadgeTone }> = {
  FAILED_LOGINS: { label: 'Đăng nhập sai', tone: 'danger' },
  OFF_HOURS: { label: 'Ngoài giờ', tone: 'warning' },
  HIGH_VOLUME: { label: 'Khối lượng cao', tone: 'warning' },
  INACTIVE: { label: 'Không hoạt động', tone: 'neutral' },
};

type Filters = { days: number | null; fromDate: string; toDate: string; departmentId: string };

const vietnamDate = (time: number) => new Date(time).toLocaleDateString('en-CA', { timeZone: 'Asia/Ho_Chi_Minh' });
const preset = (days: number, departmentId: string): Filters =>
  ({ days, fromDate: vietnamDate(Date.now() - (days - 1) * DAY_MS), toDate: vietnamDate(Date.now()), departmentId });
const displayDate = (day: string) => day.split('-').reverse().join('/');
const number = (value: number) => value.toLocaleString('vi-VN');

function filterError({ fromDate, toDate }: Filters): { field: 'fromDate' | 'toDate'; text: string } | null {
  if (!fromDate) return { field: 'fromDate', text: 'Chọn ngày bắt đầu' };
  if (!toDate) return { field: 'toDate', text: 'Chọn ngày kết thúc' };
  if (toDate < fromDate) return { field: 'toDate', text: 'Ngày kết thúc phải sau ngày bắt đầu' };
  if ((Date.parse(toDate) - Date.parse(fromDate)) / DAY_MS >= 366) return { field: 'toDate', text: 'Khoảng thời gian không được vượt quá 366 ngày' };
  return null;
}

function alertText(alert: ActivityAlert): string {
  switch (alert.type) {
    case 'FAILED_LOGINS':
      return `${alert.count} lần đăng nhập thất bại${alert.lockedAt ? ` · tạm khóa ${formatDateTime(alert.lockedAt)}` : ''}`;
    case 'OFF_HOURS': return `${alert.count} thao tác ngoài 06:00–22:00 trong ${alert.days} ngày`;
    case 'HIGH_VOLUME': return `${number(alert.count)} thao tác ghi dữ liệu · gấp ${alert.ratio?.toLocaleString('vi-VN')} lần trung bình`;
    case 'INACTIVE': return `Đang hoạt động nhưng không đăng nhập ${alert.days} ngày`;
  }
}

export function ActivityDashboardPage({ forbidden }: { forbidden?: string }) {
  const { can } = useAuth();
  const allowed = can('audit.view');
  const [draft, setDraft] = useState<Filters>(() => preset(7, ''));
  const [applied, setApplied] = useState<Filters>(draft);
  const [departments, setDepartments] = useState<AdminDepartment[]>([]);
  const [data, setData] = useState<AdminActivity | null>(null);
  const [loadedAt, setLoadedAt] = useState<Date | null>(null);
  const [failure, setFailure] = useState<'forbidden' | 'load' | null>(null);
  const [retry, setRetry] = useState(0);
  const invalid = filterError(draft);

  useEffect(() => {
    if (!allowed) return;
    const controller = new AbortController();
    adminDashboardApi.departments(controller.signal).then(setDepartments).catch(() => setDepartments([]));
    return () => controller.abort();
  }, [allowed]);

  useEffect(() => {
    if (!allowed) return;
    const controller = new AbortController();
    setData(null);
    setFailure(null);
    activityDashboardApi.get(applied.fromDate, applied.toDate, applied.departmentId, controller.signal)
      .then((result) => { setData(result); setLoadedAt(new Date()); })
      .catch((error) => {
        if (!controller.signal.aborted) setFailure(error instanceof ApiError && error.status === 403 ? 'forbidden' : 'load');
      });
    return () => controller.abort();
  }, [allowed, applied, retry]);

  const breadcrumb = (
    <nav className="breadcrumb" aria-label="Đường dẫn"><span>Quản trị</span><span className="breadcrumb__separator">/</span><span className="breadcrumb__current" aria-current="page">Bảng điều khiển</span></nav>
  );
  if (!allowed || failure === 'forbidden') {
    return (
      <>
        {breadcrumb}
        <Alert tone="warning" title="Bạn không có quyền xem bảng điều khiển">
          Chức năng này chỉ dành cho người có quyền xem nhật ký truy vết.
        </Alert>
      </>
    );
  }

  function apply(next: Filters) {
    setDraft(next);
    if (!filterError(next)) setApplied({ ...next });
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    apply(draft);
  }

  /** Mở nhật ký với đúng khoảng thời gian và phòng ban đang xem. */
  function logs(extra: { actorId?: string; action?: string; departmentId?: string } = {}) {
    const params = new URLSearchParams({ fromDate: applied.fromDate, toDate: applied.toDate });
    const departmentId = extra.actorId ? '' : extra.departmentId ?? applied.departmentId;
    if (departmentId) {
      params.set('departmentId', departmentId);
      params.set('departmentName', departments.find((d) => d.departmentId === departmentId)?.departmentName ?? '');
    }
    if (extra.actorId) params.set('actorId', extra.actorId);
    if (extra.action) params.set('action', extra.action);
    return `${ROUTES.auditLogs}?${params}`;
  }

  const departmentColumns: Column<DepartmentActivity>[] = [
    { key: 'name', header: 'Phòng ban', render: (row) => <Link className="activity-row-link" to={logs({ departmentId: row.departmentId })}>{row.departmentName}</Link> },
    { key: 'accounts', header: 'Tài khoản', width: 90, align: 'end', render: (row) => number(row.accounts) },
    { key: 'active', header: 'Có hoạt động', width: 110, align: 'end', render: (row) => number(row.activeAccounts) },
    { key: 'logins', header: 'Đăng nhập', width: 90, align: 'end', render: (row) => number(row.logins) },
    { key: 'operations', header: 'Thao tác', width: 80, align: 'end', render: (row) => number(row.operations) },
    { key: 'failed', header: 'Thất bại', width: 80, align: 'end', render: (row) => number(row.failedLogins) },
  ];
  const accountColumns: Column<ActiveAccount>[] = [
    {
      key: 'account', header: 'Tài khoản',
      render: (row) => (
        <Link className="activity-row-link cell-stack" to={logs({ actorId: row.userId })}>
          <span>{row.fullName}</span>
          <span className="cell-stack__secondary">{row.username}</span>
        </Link>
      ),
    },
    { key: 'department', header: 'Phòng ban', render: (row) => row.departmentName },
    { key: 'logins', header: 'Đăng nhập', width: 100, align: 'end', render: (row) => number(row.logins) },
    { key: 'operations', header: 'Thao tác', width: 100, align: 'end', render: (row) => number(row.operations) },
    { key: 'last', header: 'Hoạt động gần nhất', width: 170, render: (row) => formatDateTime(row.lastActedAt) },
  ];

  const totals = data?.totals;
  const change = totals?.previousLogins ? Math.round((totals.logins - totals.previousLogins) / totals.previousLogins * 100) : null;

  return (
    <>
      {breadcrumb}
      <div className="page-header">
        <div className="page-header__title">
          <h1>Bảng điều khiển</h1>
          <p>Tổng hợp hoạt động tài khoản theo phòng ban. Chỉ xem, không thay đổi nhật ký hay tài khoản.</p>
        </div>
        <ButtonLink to={ROUTES.auditLogs} variant="secondary">Mở nhật ký hệ thống</ButtonLink>
      </div>

      {forbidden && (
        <Alert tone="warning" title="Bạn không có quyền truy cập trang đã yêu cầu">
          {forbidden} nằm ngoài phạm vi được phân quyền. Hệ thống đã chuyển bạn về trang làm việc.
        </Alert>
      )}

      <form className="card activity-filters" onSubmit={submit} aria-label="Bộ lọc bảng điều khiển" noValidate>
        <div className="activity-filters__row">
          <div className="field">
            <span className="field__label">Khoảng thời gian</span>
            <div className="area-segmented">
              {PRESETS.map((item) => (
                <button key={item.days} type="button" aria-pressed={draft.days === item.days}
                  className={`area-segmented__option${draft.days === item.days ? ' area-segmented__option--active' : ''}`}
                  onClick={() => apply(preset(item.days, draft.departmentId))}>{item.label}</button>
              ))}
              <button type="button" aria-pressed={draft.days === null}
                className={`area-segmented__option${draft.days === null ? ' area-segmented__option--active' : ''}`}
                onClick={() => setDraft((d) => ({ ...d, days: null }))}>Tùy chọn</button>
            </div>
          </div>
          <InputField label="Từ ngày" type="date" value={draft.fromDate} error={invalid?.field === 'fromDate' ? invalid.text : undefined}
            onChange={(event) => setDraft((d) => ({ ...d, days: null, fromDate: event.target.value }))} />
          <InputField label="Đến ngày" type="date" value={draft.toDate} error={invalid?.field === 'toDate' ? invalid.text : undefined}
            onChange={(event) => setDraft((d) => ({ ...d, days: null, toDate: event.target.value }))} />
          <SelectField label="Phòng ban" placeholder="Tất cả phòng ban" value={draft.departmentId}
            options={departments.map((d) => ({ value: d.departmentId, label: d.departmentName }))}
            onChange={(departmentId) => setDraft((d) => ({ ...d, departmentId }))} />
          <div className="activity-filters__actions">
            <Button type="submit">Áp dụng</Button>
            <Button variant="secondary" onClick={() => apply(preset(7, ''))}>Đặt lại</Button>
          </div>
        </div>
        <p className="card-subtitle">
          Đang xem {applied.fromDate === applied.toDate ? displayDate(applied.fromDate) : `${displayDate(applied.fromDate)} – ${displayDate(applied.toDate)}`}
          {' · '}{departments.find((d) => d.departmentId === applied.departmentId)?.departmentName ?? 'Tất cả phòng ban'}
          {loadedAt && data && ` · cập nhật lúc ${formatDateTime(loadedAt)}`}
        </p>
      </form>

      {invalid ? null : failure ? (
        <Alert tone="danger" title="Không tải được bảng điều khiển" action={<button type="button" className="alert__link" onClick={() => setRetry((n) => n + 1)}>Tải lại</button>}>
          Hệ thống chưa tổng hợp được số liệu. Đây không phải kỳ không có hoạt động.
        </Alert>
      ) : !data || !totals ? (
        <p role="status">Đang tải số liệu…</p>
      ) : data.topAccounts.length === 0 ? (
        <Alert tone="info" title="Không có hoạt động nào trong khoảng thời gian đã chọn">
          Đổi khoảng thời gian hoặc phòng ban để xem lại.
        </Alert>
      ) : (
        <>
          <StatGrid stats={[
            { label: 'Tài khoản có hoạt động', value: `${number(totals.activeAccounts)} / ${number(totals.accounts)}`, hint: 'Trong kỳ đang xem', icon: 'users', to: logs() },
            { label: 'Lượt đăng nhập', value: number(totals.logins), hint: change === null ? 'Kỳ trước chưa có đăng nhập' : `${change > 0 ? '+' : ''}${change}% so với kỳ trước`, icon: 'user', to: logs({ action: 'LOGIN_SUCCESS' }) },
            { label: 'Đăng nhập thất bại', value: number(totals.failedLogins), hint: `${totals.lockedAccounts} tài khoản bị tạm khóa`, icon: 'alert', to: logs({ action: 'LOGIN_FAILED' }) },
            { label: 'Thao tác ghi dữ liệu', value: number(totals.operations), hint: 'Tạo, sửa, duyệt, đổi trạng thái', icon: 'activity', to: logs() },
          ]} />

          <div className="activity-main">
            <TableCard title="Hoạt động theo phòng ban" subtitle="Chọn một dòng để mở nhật ký của phòng ban">
              <DataTable columns={departmentColumns} rows={data.departments} rowKey={(row) => row.departmentId} />
            </TableCard>
            <PanelCard title="Cảnh báo bất thường" subtitle="Chọn một cảnh báo để mở nhật ký tương ứng">
              {data.alerts.length === 0 ? (
                <Alert tone="success" title="Không phát hiện tài khoản bất thường trong kỳ">Các khối khác vẫn hiển thị bình thường.</Alert>
              ) : data.alerts.map((alert) => (
                <Link key={`${alert.type}:${alert.userId}`} className="activity-alert"
                  to={logs({ actorId: alert.userId, action: alert.type === 'FAILED_LOGINS' ? 'LOGIN_FAILED' : undefined })}>
                  <span className="cell-stack">
                    <strong>{alert.username}</strong>
                    <span className="cell-stack__secondary">{alertText(alert)}</span>
                  </span>
                  <StatusBadge {...ALERT_BADGE[alert.type]} />
                </Link>
              ))}
            </PanelCard>
          </div>

          <TableCard title="Tài khoản hoạt động nhiều nhất" subtitle="5 tài khoản có nhiều thao tác nhất trong kỳ">
            <DataTable columns={accountColumns} rows={data.topAccounts} rowKey={(row) => row.userId} />
          </TableCard>
        </>
      )}
    </>
  );
}
