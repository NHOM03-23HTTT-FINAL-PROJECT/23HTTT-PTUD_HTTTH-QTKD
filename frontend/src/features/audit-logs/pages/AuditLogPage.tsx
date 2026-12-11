import { useEffect, useMemo, useState, type FormEvent } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Pagination } from '@/components/data-table/Pagination';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { InputField } from '@/components/form/InputField';
import { SelectField } from '@/components/form/SelectField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { adminDashboardApi, type AdminDepartment, type AdminUser } from '@/features/dashboard/api/adminDashboardApi';
import { ApiError } from '@/lib/http/client';
import { formatDateTime } from '@/utils/format';
import { auditLogApi } from '../api/auditLogApi';
import {
  EMPTY_AUDIT_FILTERS, type AuditFieldChange, type AuditFilterOptions, type AuditFilters, type AuditLogDetail, type AuditLogItem, type AuditLogPage,
} from '../types/auditLog';
import { actionLabel, entityTypeLabel, formatAuditValue, customerAuditFieldLabel, auditStatusLabel } from '../utils/auditLabels';
import { auditFilterMessage, validateAuditFilters, type AuditFilterError } from '../utils/auditQuery';
import './AuditLogPage.css';

const PAGE_SIZES = [20, 50, 100] as const;
const FILTER_FIELDS = new Set<AuditFilterError['field']>(['fromDate', 'toDate', 'entityId', 'actorId', 'page', 'pageSize']);

/** Lấy lỗi lọc từ body 400 của BE, nếu có. */
function serverFilterError(error: unknown): AuditFilterError | null {
  if (!(error instanceof ApiError) || error.code !== 'VALIDATION') return null;
  const body = error.detail as unknown as { field?: string; reason?: string };
  return body.field && body.reason && FILTER_FIELDS.has(body.field as AuditFilterError['field'])
    ? { field: body.field as AuditFilterError['field'], reason: body.reason }
    : null;
}

/** UC-CHUNG-06 · Tra cứu nhật ký truy vết. Đọc từ API thật; không ghi gì ngoài việc BE tự ghi lại lượt tra cứu. */
export function AuditLogPage() {
  const [params] = useSearchParams();
  // A1: mở từ chi tiết hồ sơ với mã đối tượng có sẵn; BE bỏ giới hạn thời gian mặc định khi có entityId.
  const initial = useMemo<AuditFilters>(() => ({
    ...EMPTY_AUDIT_FILTERS,
    entityId: params.get('entityId') ?? '',
    // Mở từ dashboard hoạt động với điều kiện lọc điền sẵn.
    fromDate: params.get('fromDate') ?? '',
    toDate: params.get('toDate') ?? '',
    actorId: params.get('actorId') ?? '',
    action: params.get('action') ?? '',
    departmentId: params.get('departmentId') ?? '',
  }), [params]);
  const [draft, setDraft] = useState<AuditFilters>(initial);
  const [applied, setApplied] = useState<AuditFilters>(initial);
  const [options, setOptions] = useState<AuditFilterOptions | null>(null);
  const [data, setData] = useState<AuditLogPage | null>(null);
  const [loading, setLoading] = useState(false);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [filterError, setFilterError] = useState<AuditFilterError | null>(null);
  const [retry, setRetry] = useState(0);
  const [detail, setDetail] = useState<AuditLogItem | null>(null);
  const [departments, setDepartments] = useState<AdminDepartment[]>([]);
  const [users, setUsers] = useState<AdminUser[]>([]);

  useEffect(() => {
    const controller = new AbortController();
    auditLogApi.options(controller.signal).then(setOptions).catch(() => setOptions(null));
    adminDashboardApi.departments(controller.signal).then(setDepartments).catch(() => setDepartments([]));
    adminDashboardApi.users(controller.signal).then(setUsers).catch(() => setUsers([]));
    return () => controller.abort();
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    setLoadError(null);
    auditLogApi.search(applied, controller.signal)
      .then((page) => { setData(page); setFilterError(null); })
      .catch((error) => {
        if (controller.signal.aborted) return;
        const filter = serverFilterError(error);
        if (filter) { setFilterError(filter); return; }
        setLoadError(error instanceof ApiError && error.status === 403
          ? 'Bạn không có quyền xem nhật ký truy vết.'
          : 'Không tải được nhật ký.');
      })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [applied, retry]);

  function search(event: FormEvent) {
    event.preventDefault();
    const problem = validateAuditFilters(draft);
    setFilterError(problem);
    if (problem) return;
    setApplied({ ...draft, page: 1 });
  }

  // A4: đặt lại về mặc định (7 ngày gần nhất).
  function reset() {
    setDraft({ ...EMPTY_AUDIT_FILTERS });
    setApplied({ ...EMPTY_AUDIT_FILTERS });
    setFilterError(null);
  }

  function showHistory(item: AuditLogItem) {
    const history: AuditFilters = {
      ...EMPTY_AUDIT_FILTERS,
      entityType: item.entityType,
      entityId: item.entityId ?? '',
    };
    setDraft(history);
    setApplied(history);
    setFilterError(null);
    setDetail(null);
  }

  const error = (field: AuditFilterError['field']) => (filterError?.field === field ? auditFilterMessage(filterError.reason) : undefined);

  const columns: Column<AuditLogItem>[] = [
    { key: 'time', header: 'Thời điểm', width: 150, render: (row) => formatDateTime(row.actedAt) },
    { key: 'actor', header: 'Người thực hiện', render: (row) => row.actorName ?? '—' },
    { key: 'action', header: 'Hành động', render: (row) => actionLabel(row.action) },
    {
      key: 'entity', header: 'Đối tượng',
      render: (row) => (
        <span className="contract-list__stack">
          <span>{entityTypeLabel(row.entityType)}</span>
          <small>{row.entityCode ?? row.entityId ?? '—'}</small>
        </span>
      ),
    },
    { key: 'status', header: 'Trạng thái', render: (row) => (row.statusBefore || row.statusAfter ? `${auditStatusLabel(row.entityType, row.statusBefore)} → ${auditStatusLabel(row.entityType, row.statusAfter)}` : '—') },
    { key: 'ip', header: 'IP', width: 130, render: (row) => row.ipAddress ?? '—' },
    { key: 'open', header: '', width: 110, align: 'end', render: (row) => <Button variant="secondary" onClick={() => setDetail(row)}>Chi tiết</Button> },
  ];

  const entityOptions = (options?.entityTypes ?? []).map((value) => ({ value, label: entityTypeLabel(value) }));
  const actorOptions = (options?.actors ?? []).map((actor) => ({ value: actor.id, label: actor.name }));
  // Tài khoản chưa có dòng nhật ký không nằm trong options nhưng vẫn phải hiện trong ô lọc.
  const presetActor = params.get('actorId');
  if (presetActor && !actorOptions.some((option) => option.value === presetActor)) {
    actorOptions.push({ value: presetActor, label: params.get('actorName') || presetActor });
  }
  /** Danh sách tài khoản chưa tải được thì không thu hẹp người thực hiện. */
  function inDepartment(actorId: string, departmentId: string | undefined) {
    const code = departments.find((d) => d.departmentId === departmentId)?.code;
    return !code || users.length === 0 || users.some((user) => user.id === actorId && user.department === code);
  }

  const departmentOptions = departments.map((d) => ({ value: d.departmentId, label: d.departmentName }));

  return (
    <>
      <nav className="breadcrumb" aria-label="Đường dẫn"><span>Quản trị</span><span className="breadcrumb__separator">/</span><span className="breadcrumb__current" aria-current="page">Nhật ký hệ thống</span></nav>
      <div className="page-header">
        <div className="page-header__title">
          <h1>Nhật ký hệ thống</h1>
          <p>Ai đã làm gì, lúc nào, trên đối tượng nào, giá trị trước và sau. Nhật ký chỉ xem, không sửa hay xóa.</p>
        </div>
      </div>

      <>
        <form className="audit-filters" onSubmit={search} aria-label="Điều kiện tìm nhật ký">
          <InputField label="Từ ngày" type="date" value={draft.fromDate} error={error('fromDate')}
             onChange={(event) => setDraft((d) => ({ ...d, fromDate: event.target.value }))} />
          <InputField label="Đến ngày" type="date" value={draft.toDate} error={error('toDate')}
            onChange={(event) => setDraft((d) => ({ ...d, toDate: event.target.value }))} />
          <SelectField label="Phòng ban" placeholder="Tất cả" options={departmentOptions} value={draft.departmentId ?? ''}
            onChange={(value) => setDraft((d) => ({ ...d, departmentId: value, actorId: inDepartment(d.actorId, value) ? d.actorId : '' }))} />
          <SelectField label="Người thực hiện" placeholder="Tất cả" options={actorOptions.filter((option) => inDepartment(option.value, draft.departmentId))} value={draft.actorId}
            onChange={(value) => setDraft((d) => ({ ...d, actorId: value }))} />
          <SelectField label="Loại đối tượng" placeholder="Tất cả" options={entityOptions} value={draft.entityType}
            onChange={(value) => setDraft((d) => ({ ...d, entityType: value, entityId: '' }))} />
          <div className="audit-filters__actions">
            <Button type="submit">Tìm</Button>
            <Button variant="secondary" onClick={reset}>Đặt lại</Button>
          </div>
        </form>

        {applied.entityId && (
          <Alert tone="info" title="Đang xem lịch sử của một đối tượng">Chọn Đặt lại để bỏ lọc.</Alert>
        )}
        {applied.action && (
          <Alert tone="info" title={`Đang lọc theo hành động: ${actionLabel(applied.action)}`}>Chọn Đặt lại để bỏ lọc.</Alert>
        )}

        {loadError && (
          <div className="contract-results__message">
            <Alert tone="danger" title={loadError} action={<button type="button" className="alert__link" onClick={() => setRetry((n) => n + 1)}>Tải lại</button>}>
              {loadError.startsWith('Bạn không có') ? 'Chỉ người có quyền nhật ký mới xem được.' : 'Kết quả hiện tại có thể chưa đầy đủ.'}
            </Alert>
          </div>
        )}

        {!loadError && loading && !data && <p role="status">Đang tải…</p>}

        {!loadError && data && data.items.length === 0 && (
          <div className="contract-results__message">
            <Alert tone="info" title="Không có nhật ký phù hợp với điều kiện tìm kiếm">Thử đổi khoảng thời gian hoặc bỏ bớt điều kiện lọc.</Alert>
          </div>
        )}

        {!loadError && data && data.items.length > 0 && (
          <section className="contract-results">
            <div className="contract-results__header">
              <h2>{loading ? 'Đang tải…' : `${data.total} bản ghi`}</h2>
            </div>
            <DataTable columns={columns} rows={data.items} rowKey={(row) => row.id} />
            <Pagination page={applied.page} total={data.total} size={applied.pageSize} sizes={PAGE_SIZES} unit="bản ghi" disabled={loading}
              onPageChange={(page) => setApplied((a) => ({ ...a, page }))}
              onSizeChange={(pageSize) => setApplied((a) => ({ ...a, pageSize, page: 1 }))} />
          </section>
        )}
      </>

      {detail && <AuditDetailDialog item={detail} onClose={() => setDetail(null)} onShowHistory={showHistory} />}
    </>
  );
}

function AuditDetailDialog({ item, onClose, onShowHistory }: { item: AuditLogItem; onClose: () => void; onShowHistory: (item: AuditLogItem) => void }) {
  const { can } = useAuth();
  const [full, setFull] = useState<AuditLogDetail | null>(null);
  const [failure, setFailure] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    auditLogApi.detail(item.id, controller.signal)
      .then(setFull)
      .catch((error) => {
        if (controller.signal.aborted) return;
        setFailure(error instanceof ApiError && error.status === 404 ? 'Không tìm thấy dòng nhật ký' : 'Không tải được chi tiết');
      });
    return () => controller.abort();
  }, [item.id]);

  // Mở đối tượng liên quan nếu còn tồn tại và người xem có quyền xem loại đó.
  function entityLink() {
    const target = {
      Contract: { path: ROUTES.contractDetail, allowed: can('contracts.view') },
      Area: { path: ROUTES.areaDetail, allowed: can('areas.view') },
      Customer: { path: ROUTES.customerDetail, allowed: can('customers.view') },
      PriceList: { path: ROUTES.priceListDetail, allowed: can('contracts.view') || can('prices.view') },
    }[item.entityType];
    if (!item.entityCode) return <span>{target ? 'Đối tượng không còn tồn tại.' : '—'}</span>;
    if (!target) return <span>{item.entityCode}</span>;
    return target.allowed
      ? <Link to={target.path(item.entityCode)}>{item.entityCode} (mở chi tiết)</Link>
      : <span>{item.entityCode} (bạn không có quyền mở)</span>;
  }

  return (
    <Dialog title="Chi tiết nhật ký" width={960} onClose={onClose} actions={<>
      {item.entityId && <Button variant="secondary" onClick={() => onShowHistory(item)}>Xem toàn bộ lịch sử đối tượng</Button>}
      <Button variant="secondary" onClick={onClose}>Đóng</Button>
    </>}>
      <dl className="audit-detail">
        <dt>Thời điểm</dt><dd>{formatDateTime(item.actedAt)}</dd>
        <dt>Người thực hiện</dt><dd>{item.actorName ?? '—'}</dd>
        <dt>Hành động</dt><dd>{actionLabel(item.action)}</dd>
        <dt>Đối tượng</dt><dd>{entityTypeLabel(item.entityType)} · {entityLink()}</dd>
        <dt>Trạng thái</dt><dd>{item.statusBefore || item.statusAfter ? <><StatusBadge label={auditStatusLabel(item.entityType, item.statusBefore)} /> → <StatusBadge label={auditStatusLabel(item.entityType, item.statusAfter)} /></> : '—'}</dd>
        <dt>IP</dt><dd>{item.ipAddress ?? '—'}</dd>
      </dl>
      {failure && <Alert tone="danger" title={failure}>Đóng hộp thoại để quay lại danh sách.</Alert>}
      {full && (
        <>
          {full.note && <p className="audit-detail__note"><strong>Ghi chú:</strong> {full.note}</p>}
          <h3>Thay đổi</h3>
          {full.changes.length === 0
            ? <p>Không có trường nào thay đổi.</p>
            : <ChangeTable changes={full.changes} entityType={item.entityType} />}
        </>
      )}
    </Dialog>
  );
}

function ChangeTable({ changes, entityType }: { changes: AuditFieldChange[]; entityType: string }) {
  return (
    // Giá trị JSON có thể rất dài: bảng tự cuộn để hộp thoại không vượt quá màn hình.
    <div className="audit-changes__scroll">
      <table className="audit-changes">
        <thead><tr><th>Trường</th><th>Trước</th><th>Sau</th></tr></thead>
        <tbody>
          {changes.map((change) => (
            <tr key={change.field}>
              <td>{entityType === 'Customer' ? customerAuditFieldLabel(change.field) : change.field}</td>
              <td><pre>{formatAuditValue(change.before)}</pre></td>
              <td><pre>{formatAuditValue(change.after)}</pre></td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
