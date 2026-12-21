import { useEffect, useRef, useState, type ReactNode } from 'react';
import { Link, useLocation, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { useToast } from '@/components/feedback/Toast';
import { Icon, type IconName } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { BOARD_ROLES } from '@/constants/roles';
import { ROUTES } from '@/constants/routes';
import { formatDateTime } from '@/utils/format';
import { areasApi } from '../api/areasApi';
import { AreaHistoryTab } from '../components/AreaHistoryTab';
import { AreaOutputsTab } from '../components/AreaOutputsTab';
import { AreaOutputHandovers } from '../components/AreaOutputHandovers';
import {
  AreaAccessDenied,
  ChildrenTab,
  ContractsTab,
  PriceListsTab,
  ServicesTab,
  StaffTab,
} from '../components/AreaRecordTabs';
import { EndStaffDialog, ServicesDialog, StaffAssignDialog, StatusDialog } from '../components/AreaOperationDialogs';
import { ChangeParentFlow } from '../components/ChangeParentFlow';
import { ExportProfileDialog } from '../components/ExportProfileDialog';
import { PathChangeTable } from '../components/PathChangeTable';
import { useAreaRecords, type AreaRecordsState } from '../hooks/useAreaRecords';
import type {
  Area,
  AreaField,
  AreaFieldChange,
  AreaPathChange,
  AreaRecordData,
  AreaRecordGroup,
  AreaRef,
  AreaStaff,
  AreaStatus,
} from '../types/area';
import { AREA_FIELD_LABELS } from '../utils/areaChanges';
import { areaTypeLabel, formatAreaSize, formatCapacity, getAreaStatusBadge } from '../utils/areaFormat';
import { ancestryOf, childrenOf } from '../utils/areaHierarchy';
import './Areas.css';

/** State khi chuyển từ biểu mẫu tạo (01.6), chỉnh sửa (04.7) hoặc sau khi đổi khu vực cha (02.7). */
export type AreaDetailState = {
  created?: boolean;
  /** Hồ sơ/thay đổi đã được ghi ở lần gửi trước, không ghi thêm. */
  replayed?: boolean;
  hierarchy?: { changes: AreaPathChange[]; previousParent: AreaRef | null };
  updated?: { changes: AreaFieldChange[]; version: number; reason: string; by: string; at: string };
  /** Vừa tạm ngưng / mở lại khu vực. */
  statusChanged?: { status: AreaStatus; reason: string };
};

/** Hộp thoại thao tác chỉ dành cho Trưởng phòng Khai thác. */
type Operation = { kind: 'staff' } | { kind: 'end-staff'; person: AreaStaff } | { kind: 'services' } | { kind: 'status' };

type TabKey = 'tong-quan' | 'phan-khu-con' | 'dich-vu' | 'nhan-su' | 'bang-gia' | 'hop-dong' | 'san-luong' | 'lich-su';

const TABS: { key: TabKey; label: string; group?: AreaRecordGroup }[] = [
  { key: 'tong-quan', label: 'Tổng quan' },
  { key: 'phan-khu-con', label: 'Phân khu' },
  { key: 'dich-vu', label: 'Dịch vụ', group: 'services' },
  { key: 'nhan-su', label: 'Nhân sự', group: 'staff' },
  { key: 'bang-gia', label: 'Bảng giá', group: 'priceLists' },
  { key: 'hop-dong', label: 'Hợp đồng', group: 'contracts' },
  { key: 'san-luong', label: 'Sản lượng' },
  { key: 'lich-su', label: 'Lịch sử biến động' },
];

/**
 * UC-ARE-13 · Xem hồ sơ chi tiết và thông tin liên kết của khu vực (13.1 → 13.11); đồng thời là trang đích của 01.6,
 * 02.7 và 04.7. Người không có quyền quản lý khu vực xem ở chế độ chỉ đọc (13.9).
 */
export function AreaDetailPage() {
  const { code = '' } = useParams();
  return <AreaDetailLoader key={code} code={code} />;
}

function AreaDetailLoader({ code }: { code: string }) {
  const [area, setArea] = useState<Area | null | undefined>(() => areasApi.getArea(code));
  const [loading, setLoading] = useState(() => !area);

  useEffect(() => {
    let active = true;
    areasApi.getOperationCatalogsAsync().catch(() => undefined);
    areasApi.fetchAreaAsync(code).then((fetched) => {
      if (active) {
        if (fetched) setArea(fetched);
        setLoading(false);
      }
    }).catch(() => {
      if (active) setLoading(false);
    });
    return () => { active = false; };
  }, [code]);

  if (loading) {
    return <div style={{ padding: '3rem', textAlign: 'center', color: 'var(--text-secondary)' }}>Đang tải dữ liệu khu vực...</div>;
  }
  if (!area) return <AreaNotFound />;
  // key theo phiên bản để làm mới toàn bộ trang sau khi cập nhật.
  return <AreaProfile key={`${area.id}-${area.version}`} area={area} onUpdateArea={setArea} />;
}

/** 13.10 · Không hiển thị tên hay chi tiết hồ sơ khi AreaId không hợp lệ hoặc đã bị gỡ. */
export function AreaNotFound() {
  return (
    <>
      <nav className="breadcrumb" aria-label="Đường dẫn">
        <span>Khu vực khai thác</span>
        <span className="breadcrumb__separator">/</span>
        <Link to={ROUTES.areaLookup}>Tra cứu khu vực</Link>
        <span className="breadcrumb__separator">/</span>
        <span className="breadcrumb__current" aria-current="page">
          Không tìm thấy hồ sơ
        </span>
      </nav>
      <section className="area-card area-empty area-empty--page">
        <span className="area-empty__icon area-empty__icon--neutral">
          <Icon name="alert" />
        </span>
        <h3>Hồ sơ khu vực không tồn tại hoặc đã bị gỡ bỏ khỏi hệ thống</h3>
        <p>Đường dẫn có thể đã cũ hoặc khu vực đã bị xóa mềm. Vui lòng quay lại danh sách để tìm khu vực khác.</p>
        <ButtonLink to={ROUTES.areaLookup}>Quay lại tra cứu khu vực</ButtonLink>
      </section>
    </>
  );
}

function AreaProfile({ area, onUpdateArea }: { area: Area; onUpdateArea?: (next: Area) => void }) {
  const location = useLocation();
  const navigate = useNavigate();
  const { can, user } = useAuth();
  const [searchParams, setSearchParams] = useSearchParams();
  const [changingParent, setChangingParent] = useState(false);
  const [exporting, setExporting] = useState(false);
  const [operation, setOperation] = useState<Operation | null>(null);
  const { showToast } = useToast();
  const [exportedAt, setExportedAt] = useState<string | null>(null);
  const state = location.state as AreaDetailState | null;
  // Cập nhật/điều chỉnh phân cấp: Trưởng phòng và Nhân viên Khai thác được giao quyền (UC-ARE-04 / 02).
  const canUpdate = can('areas.update');
  // Phân công nhân sự, gán dịch vụ, tạm ngưng: chỉ Trưởng phòng Khai thác (13.1 / 13.3 / 13.4).
  const canManage = can('areas.manage');
  const role = user?.primaryRole.code;
  const isOperationsManager = role === 'TP_KT';
  const canViewHandover = can('outputs.view');
  const canHandOver = isOperationsManager && canViewHandover && canManage;
  const isBoard = !!role && BOARD_ROLES.includes(role);
  const canViewHistory = isOperationsManager || isBoard;
  const canViewOutput = isOperationsManager || role === 'NV_KT' || role === 'NV_KTOAN' || role === 'TP_KTOAN' || isBoard;
  const canViewContracts = can('contracts.view') || isOperationsManager || role === 'NV_KT';
  const canViewPrices = can('prices.view');
  const records = useAreaRecords(area.id, canViewPrices, canViewContracts);

  // Các lối tắt quản lý mở đúng hộp thoại sau khi Trưởng phòng chọn khu vực từ sidebar.
  const requestedAction = searchParams.get('action');
  useEffect(() => {
    if (!requestedAction) return;
    if (requestedAction === 'parent' && canUpdate) setChangingParent(true);
    if (requestedAction === 'staff' && canManage) setOperation({ kind: 'staff' });
    const next = new URLSearchParams(searchParams);
    next.delete('action');
    setSearchParams(next, { replace: true, state: location.state });
    // Chỉ xử lý một lần khi URL yêu cầu mở thao tác.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [area.code, requestedAction]);

  // Vùng làm việc giữ vị trí cuộn giữa các trang: đưa về đầu để thấy banner kết quả (01.6 / 02.7 / 04.7).
  useEffect(() => {
    document.querySelector('.app-shell__workspace')?.scrollTo(0, 0);
  }, []);

  // Cây từ API như các trang khu vực khác; bản lưu cục bộ chỉ để hiển thị ngay trong lúc chờ.
  const [tree, setTree] = useState<Area[]>(() => areasApi.getTree());
  useEffect(() => {
    areasApi.fetchTreeAsync().then((t) => {
      if (t?.length) setTree(t);
    });
  }, [area.code, area.version]);
  const chain = ancestryOf(tree, area.code);
  const parent = chain.length > 1 ? chain[chain.length - 2] : null;
  const children = childrenOf(tree, area.code);
  const listPath = ROUTES.areaLookup;
  const changedFields = new Set<AreaField>(state?.updated?.changes.map((c) => c.field) ?? []);
  if (state?.hierarchy) changedFields.add('parentCode');

  const requestedTab = searchParams.get('tab');
  const normalizedTab = requestedTab === 'ban-giao' ? 'san-luong' : requestedTab;
  const tab = TABS.find(item => item.key === normalizedTab)?.key ?? 'tong-quan';
  const visibleTabs = TABS.filter(item => {
    switch (item.key) {
      case 'bang-gia': return canViewPrices;
      case 'hop-dong': return canViewContracts;
      case 'san-luong': return canViewOutput;
      case 'lich-su': return canViewHistory;
      default: return true;
    }
  });
  const denied = !visibleTabs.some(item => item.key === tab);
  const showHandover = requestedTab === 'ban-giao' || searchParams.get('view') === 'ban-giao';
  // Giữ state điều hướng để banner kết quả thao tác không mất khi đổi tab.
  const selectTab = (key: TabKey) => setSearchParams(key === 'tong-quan' ? {} : { tab: key }, { replace: true, state: location.state });

  /** Sau phân công / gán dịch vụ: tải lại nhóm liên kết và đọc lại hồ sơ để tab Lịch sử biến động có mục mới. */
  function afterOperation(group: AreaRecordGroup, title: string, description: string) {
    setOperation(null);
    records.retry(group);
    showToast({ title, description });
    areasApi.fetchAreaAsync(area.code).then((fresh) => {
      if (fresh) onUpdateArea?.(fresh);
    });
    navigate(`${location.pathname}${location.search}`, { replace: true, state: location.state });
  }

  const badge = getAreaStatusBadge(area.status);
  const openArea = (code: string) => navigate(ROUTES.areaDetail(code));

  function tabCount(key: TabKey, group?: AreaRecordGroup): number | undefined {
    if (key === 'phan-khu-con') return children.length;
    if (!group) return undefined;
    const groupState = records.state[group];
    if (groupState.status !== 'ok') return undefined;
    if (group === 'contracts') return (groupState.data as AreaRecordData['contracts'])?.total;
    if (group === 'priceLists') return new Set((groupState.data as AreaRecordData['priceLists']).map(price => price.code)).size;
    return (groupState.data as unknown[]).length;
  }


  return (
    <>
      <nav className="breadcrumb" aria-label="Đường dẫn">
        <Link to={listPath}>Khu vực</Link>
        <span className="breadcrumb__separator">/</span>
        <span className="breadcrumb__current" aria-current="page">
          {area.code}
        </span>
      </nav>

      <div className="page-header">
        <div className="page-header__title">
          <div className="area-title">
            <h1>{area.name}</h1>
            <StatusBadge label={badge.label} tone={badge.tone} />
          </div>
        </div>
        <div className="page-header__actions">
          <Button variant="secondary" onClick={() => setExporting(true)}>
            Xuất lý lịch
          </Button>
          {canUpdate && (
            <AreaActionsMenu
              area={area}
              canManage={canManage}
              onChangeParent={() => setChangingParent(true)}
              onOperation={(kind) => setOperation({ kind })}
            />
          )}
        </div>
      </div>

      <ResultBanners area={area} parent={parent} state={state} />
      {area.status === 'suspended' && <SuspensionNotice area={area} />}
      {exportedAt && (
        <Alert tone="success" title="Đã xuất file lý lịch khu vực">
          Tệp lý lịch {area.code} được mở để in/lưu PDF lúc {formatDateTime(exportedAt)}; nhật ký đã ghi nhận người xuất và thời
          điểm xuất.
        </Alert>
      )}

      <div className="area-tabs" role="tablist" aria-label="Nhóm thông tin">
        {visibleTabs.map((item) => {
          const count = tabCount(item.key, item.group);
          return (
            <button
              key={item.key}
              type="button"
              role="tab"
              aria-selected={tab === item.key}
              className={tab === item.key ? 'area-tabs__tab area-tabs__tab--active' : 'area-tabs__tab'}
              onClick={() => selectTab(item.key)}
            >
              {count === undefined ? item.label : `${item.label} (${count})`}
            </button>
          );
        })}
      </div>

      {denied && <AreaAccessDenied description={tab === 'san-luong'
        ? 'Bạn chưa được cấp quyền xem dữ liệu sản lượng.' : 'Bạn chưa được cấp quyền xem thông tin này.'} />}
      {tab === 'tong-quan' && (
        <>
          <OverviewSummary childCount={children.length} records={records.state} canViewPrices={canViewPrices}
            canViewContracts={canViewContracts} onSelect={selectTab} />
          <div className="area-layout">
            <div className="area-layout__main">
              <section className="area-card">
                <div className="area-card__heading">
                  <h2>Thông tin khu vực</h2>
                </div>
                <dl className="area-detail__grid">
                  <DetailItem label="Mã khu vực" changed={changedFields.has('code')} value={<span className="area-code">{area.code}</span>} />
                  <DetailItem label="Loại mặt bằng" changed={changedFields.has('type')} value={areaTypeLabel(area.type)} />
                  <DetailItem
                    label="Khu vực cấp cha"
                    changed={changedFields.has('parentCode')}
                    value={
                      parent ? (
                        <Link to={ROUTES.areaDetail(parent.code)} className="area-detail__link">
                          {parent.name}
                        </Link>
                      ) : (
                        'Không có'
                      )
                    }
                  />
                  <DetailItem label="Cấp phân cấp" value={`Cấp ${area.level}`} />
                </dl>
                <hr className="area-card__divider" />
                <div className="area-card__heading"><h2>Thông số kỹ thuật</h2></div>
                <dl className="area-detail__grid">
                  <DetailItem label="Diện tích mặt bằng" changed={changedFields.has('areaSize')} value={formatAreaSize(area.areaSize)} />
                  <DetailItem
                    label="Sức chứa thiết kế"
                    changed={changedFields.has('capacity') || changedFields.has('capacityUnit')}
                    value={formatCapacity(area.capacity, area.capacityUnit)}
                  />
                  <DetailItem label="Tọa độ GPS" changed={changedFields.has('gps')} value={area.gps || 'Chưa cập nhật'} />
                  <DetailItem label="Quy chuẩn kỹ thuật" changed={changedFields.has('standards')} value={area.standards || 'Chưa cập nhật'} />
                </dl>
              </section>

              {state?.updated && state.updated.changes.length > 0 && (
                <section className="area-card">
                  <div className="area-card__heading">
                    <h2>Thay đổi vừa lưu</h2>
                    <p>
                      Ghi nhật ký: {state.updated.by} · {formatDateTime(state.updated.at)}
                      {state.updated.reason && ` · Lý do: ${state.updated.reason}`}
                    </p>
                  </div>
                  <div className="path-table__wrap">
                    <table className="path-table">
                      <thead>
                        <tr>
                          <th scope="col">Trường</th>
                          <th scope="col">Trước</th>
                          <th scope="col">Sau</th>
                        </tr>
                      </thead>
                      <tbody>
                        {state.updated.changes.map((change) => (
                          <tr key={change.field}>
                            <th scope="row">{AREA_FIELD_LABELS[change.field]}</th>
                            <td>
                              <del className="path-table__before">{change.before}</del>
                            </td>
                            <td>
                              <span className="path-table__after">{change.after}</span>
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                </section>
              )}

              {state?.hierarchy && state.hierarchy.changes.length > 0 && (
                <section className="area-card">
                  <div className="area-card__heading">
                    <h2>Thay đổi cấu trúc phân cấp</h2>
                  </div>
                  <PathChangeTable changes={state.hierarchy.changes} saved />
                </section>
              )}
            </div>

            <aside className="area-layout__side">
              <section className="side-card">
                <h2 className="side-card__title">Cấu trúc phân cấp</h2>
                <ul className="area-profile-tree">
                  {(chain.length ? chain : [area]).reduceRight<ReactNode>((branch, node) => (
                    <li key={node.code}>
                      <AreaTreeLabel area={node} current={node.code === area.code} />
                      {branch ? <ul>{branch}</ul> : children.length > 0 && <ul>
                        {children.map(child => <li key={child.code}><AreaTreeLabel area={child} /></li>)}
                      </ul>}
                    </li>
                  ), null)}
                </ul>
                {children.length > 0 && <Button variant="ghost" onClick={() => selectTab('phan-khu-con')}>Xem phân khu <Icon name="arrow-right" size={14} /></Button>}
              </section>
              <section className="side-card">
                <h2 className="side-card__title">Thông tin quản lý</h2>
                <div className="side-card__item">
                  <span className="side-card__label">Phiên bản</span>
                  <span className="side-card__value">{area.version}</span>
                </div>
                <div className="side-card__item">
                  <span className="side-card__label">Người tạo</span>
                  <span className="side-card__value">
                    {area.createdAt ? area.createdBy : 'Chưa ghi nhận'}
                  </span>
                </div>
                {area.createdAt && (
                  <div className="side-card__item">
                    <span className="side-card__label">Ngày tạo</span>
                    <span className="side-card__value">{formatDateTime(area.createdAt)}</span>
                  </div>
                )}
              </section>
            </aside>
          </div>
        </>
      )}

      {tab === 'phan-khu-con' && <ChildrenTab items={children} onOpen={openArea} />}
      {tab === 'dich-vu' && (
        <ServicesTab
          state={records.state.services}
          onAssign={canManage ? () => setOperation({ kind: 'services' }) : undefined}
          onRetry={() => records.retry('services')}
        />
      )}
      {tab === 'nhan-su' && (
        <StaffTab
          state={records.state.staff}
          onAssign={canManage ? () => setOperation({ kind: 'staff' }) : undefined}
          onEnd={canManage ? (person) => setOperation({ kind: 'end-staff', person }) : undefined}
          onRetry={() => records.retry('staff')}
        />
      )}
      {!denied && tab === 'bang-gia' && <PriceListsTab state={records.state.priceLists} onRetry={() => records.retry('priceLists')} />}
      {!denied && tab === 'hop-dong' && <ContractsTab area={area} />}
      {!denied && tab === 'san-luong' && <>
        {canViewHandover && <div className="area-output-views" aria-label="Chế độ xem sản lượng">
          <Button variant={showHandover ? 'ghost' : 'secondary'} aria-pressed={!showHandover} onClick={() => selectTab('san-luong')}>Tra cứu sản lượng</Button>
          <Button variant={showHandover ? 'secondary' : 'ghost'} aria-pressed={showHandover}
            onClick={() => setSearchParams({ tab: 'san-luong', view: 'ban-giao' }, { replace: true, state: location.state })}>Bàn giao</Button>
        </div>}
        {showHandover && canViewHandover && <AreaOutputHandovers area={area} canHandOver={canHandOver} />}
        {showHandover && !canViewHandover && <AreaAccessDenied description="Bạn chưa được cấp quyền xem bàn giao sản lượng." />}
        {!showHandover && <AreaOutputsTab area={area} />}
      </>}
      {!denied && tab === 'lich-su' && <AreaHistoryTab area={area} />}

      {changingParent && (
        <ChangeParentFlow
          area={area}
          onClose={() => setChangingParent(false)}
          onChanged={(result) => {
            setChangingParent(false);
            if (result.area) onUpdateArea?.(result.area);
            const next: AreaDetailState = {
              replayed: result.replayed,
              hierarchy: { changes: result.changes, previousParent: result.previousParent },
            };
            navigate(ROUTES.areaDetail(area.code), { replace: true, state: next });
          }}
        />
      )}

      {operation?.kind === 'staff' && (
        <StaffAssignDialog
          area={area}
          current={records.state.staff.status === 'ok' ? records.state.staff.data : []}
          onClose={() => setOperation(null)}
          onDone={(person) => {
            afterOperation('staff', 'Đã phân công nhân sự', `${person.name} phụ trách ${area.code}.`);
            selectTab('tong-quan');
          }}
        />
      )}
      {operation?.kind === 'end-staff' && (
        <EndStaffDialog
          area={area}
          person={operation.person}
          onClose={() => setOperation(null)}
          onDone={() => afterOperation('staff', 'Đã kết thúc phân công', `${operation.person.name} thôi phụ trách ${area.code}.`)}
        />
      )}
      {operation?.kind === 'services' && (
        <ServicesDialog
          area={area}
          current={records.state.services.status === 'ok' ? records.state.services.data : []}
          onClose={() => setOperation(null)}
          onDone={(summary) => {
            afterOperation('services', 'Đã cập nhật dịch vụ khai thác', `Danh mục dịch vụ của ${area.code}: ${summary}.`);
            selectTab('dich-vu');
          }}
        />
      )}
      {operation?.kind === 'status' && (
        <StatusDialog
          area={area}
          parent={parent}
          childCount={children.length}
          activeContracts={records.state.contracts.status === 'ok' ? (records.state.contracts.data?.summary.active ?? null) : null}
          onClose={() => setOperation(null)}
          onDone={(next) => {
            setOperation(null);
            onUpdateArea?.(next);
            const entry = next.history?.length ? next.history[next.history.length - 1] : null;
            const state: AreaDetailState = { statusChanged: { status: next.status, reason: entry?.reason ?? '' } };
            showToast({
              title: next.status === 'suspended' ? 'Đã tạm ngưng khu vực' : 'Đã mở lại hoạt động',
              description: `${next.name} (${next.code}) đã chuyển sang trạng thái ${next.status === 'suspended' ? 'Tạm ngưng' : 'Hoạt động'}.`,
            });
            navigate(ROUTES.areaDetail(area.code), { replace: true, state });
          }}
        />
      )}

      {exporting && (
        <ExportProfileDialog
          area={area}
          chain={chain}
          items={children}
          records={records.state}
          canViewPrices={canViewPrices}
          canViewContracts={canViewContracts}
          canViewHistory={canViewHistory}
          onClose={() => setExporting(false)}
          onExported={(at) => {
            setExporting(false);
            setExportedAt(at);
          }}
        />
      )}
    </>
  );
}

/** Lần tạm ngưng đang có hiệu lực; khu vực con tạm ngưng theo cấp trên và dữ liệu nạp sẵn không có dòng nhật ký riêng. */
function SuspensionNotice({ area }: { area: Area }) {
  const entry = [...area.history].reverse().find((h) => h.kind === 'status' && h.action === 'Tạm ngưng khu vực');
  return (
    <Alert tone="warning" title="Khu vực đang tạm ngưng">
      {entry ? (
        <>
          Tạm ngưng từ {formatDateTime(entry.at)} bởi {entry.by}
          {entry.byTitle ? ` (${entry.byTitle})` : ''}
          {entry.reason ? ` · Lý do: ${entry.reason}` : ''}.
        </>
      ) : (
        'Khu vực này không có nhật ký tạm ngưng riêng: khu vực bị tạm ngưng theo khu vực cấp trên hoặc là dữ liệu nạp sẵn.'
      )}
    </Alert>
  );
}

function ResultBanners({ area, parent, state }: { area: Area; parent: Area | null; state: AreaDetailState | null }) {
  return (
    <>
      {state?.created && (
        <Alert tone="success" title="Tạo mới khu vực thành công">
          {state.replayed && 'Hồ sơ đã được ghi ở lần gửi trước, hệ thống không tạo thêm hồ sơ. '}
          Hồ sơ {area.code} đã được lưu với trạng thái Hoạt động. Nhật ký đã ghi nhận người tạo, thời điểm và toàn bộ thông số ban đầu.
        </Alert>
      )}
      {state?.updated && (
        <Alert tone="success" title="Cập nhật thông tin khu vực thành công">
          {state.replayed
            ? 'Thay đổi đã được ghi ở lần gửi trước, hệ thống không áp dụng lại. '
            : `Đã lưu phiên bản ${state.updated.version} với ${state.updated.changes.length} thay đổi. `}
          Thông tin khu vực trên bảng giá, hợp đồng, phiếu sản lượng đã phát sinh được giữ nguyên.
        </Alert>
      )}
      {state?.statusChanged &&
        (state.statusChanged.status === 'suspended' ? (
          <Alert tone="warning" title="Đã tạm ngưng khu vực">
            {area.code} chuyển sang Tạm ngưng (phiên bản {area.version}). Không lập mới bảng giá, hợp đồng, phiếu sản lượng tại khu vực
            và phân khu con; hợp đồng đang khai thác giữ hiệu lực. Lý do: {state.statusChanged.reason}
          </Alert>
        ) : (
          <Alert tone="success" title="Đã mở lại hoạt động khu vực">
            {area.code} trở lại Hoạt động (phiên bản {area.version}). Lý do: {state.statusChanged.reason}
          </Alert>
        ))}
      {state?.hierarchy && !state.updated && (
        <Alert tone="success" title="Cập nhật cấu trúc phân cấp thành công">
          {state.replayed
            ? 'Thay đổi đã được ghi ở lần gửi trước, hệ thống không áp dụng lại.'
            : `${area.name} đã chuyển từ ${state.hierarchy.previousParent?.name ?? 'Cấp 1 độc lập'} sang ${parent?.name ?? '—'} (${
                state.hierarchy.changes[0]?.levelBefore === area.level ? `vẫn ở Cấp ${area.level}` : `nay ở Cấp ${area.level}`
              }). Đường dẫn phân cấp của ${state.hierarchy.changes.length - 1} phân khu con trực thuộc đã được đồng bộ lại.`}
        </Alert>
      )}
    </>
  );
}

function OverviewSummary({ childCount, records, canViewPrices, canViewContracts, onSelect }: {
  childCount: number;
  records: AreaRecordsState;
  canViewPrices: boolean;
  canViewContracts: boolean;
  onSelect: (tab: TabKey) => void;
}) {
  const prices = records.priceLists;
  const contracts = records.contracts;
  const services = records.services;
  const staff = records.staff;
  const loadingValue = (status: string) => status === 'error' ? '—' : '…';
  const metrics: { tab: TabKey; label: string; value: ReactNode; note: string }[] = [
    { tab: 'phan-khu-con', label: 'Phân khu', value: childCount, note: 'Trực thuộc' },
    { tab: 'dich-vu', label: 'Dịch vụ', value: services.status === 'ok' ? services.data.length : loadingValue(services.status), note: 'Được phép cung cấp' },
    { tab: 'nhan-su', label: 'Nhân sự', value: staff.status === 'ok' ? staff.data.length : loadingValue(staff.status), note: 'Đang phụ trách' },
  ];
  if (canViewPrices) metrics.push({
    tab: 'bang-gia', label: 'Bảng giá', note: 'Đang áp dụng',
    value: prices.status === 'ok' ? new Set(prices.data.filter(price => price.status === 'active').map(price => price.code)).size : loadingValue(prices.status),
  });
  if (canViewContracts) metrics.push({
    tab: 'hop-dong', label: 'Hợp đồng', note: 'Đang khai thác',
    value: contracts.status === 'ok' ? contracts.data?.summary.active ?? '—' : loadingValue(contracts.status),
  });

  return (
    <div className="area-overview-metrics">
      {metrics.map(metric => <button key={metric.tab} type="button" onClick={() => onSelect(metric.tab)}>
        <span>{metric.label}</span><strong>{metric.value}</strong><small>{metric.note}</small>
      </button>)}
    </div>
  );
}

function AreaTreeLabel({ area, current }: { area: Area; current?: boolean }) {
  const info = <><strong>{area.name}</strong><small>{area.code}</small></>;
  return current ? <span className="area-profile-tree__label area-profile-tree__label--current" aria-current="page">{info}</span>
    : <Link className="area-profile-tree__label" to={ROUTES.areaDetail(area.code)}>{info}</Link>;
}

function DetailItem({ label, value, wide, changed }: { label: string; value: ReactNode; wide?: boolean; changed?: boolean }) {
  return (
    <div className={wide ? 'area-detail__item area-detail__item--wide' : 'area-detail__item'}>
      <dt>{label}</dt>
      <dd>{value}</dd>
      {changed && <span className="area-tag area-tag--info">Mới cập nhật</span>}
    </div>
  );
}

type MenuItem = { label: string; hint: string; icon: IconName; onSelect?: () => void; tone?: 'danger' };

/**
 * "Chỉnh sửa ▾" (13.1 / 04.0): Cập nhật thông tin (UC-ARE-04), Điều chỉnh phân cấp (UC-ARE-02) cho người có quyền cập nhật;
 * nhóm Phân công nhân sự, Gán dịch vụ, Tạm ngưng / Mở lại chỉ Trưởng phòng Khai thác thấy và thực hiện.
 */
type AreaActionsMenuProps = {
  area: Area;
  canManage: boolean;
  onChangeParent: () => void;
  onOperation: (kind: 'staff' | 'services' | 'status') => void;
};

function AreaActionsMenu({ area, canManage, onChangeParent, onOperation }: AreaActionsMenuProps) {
  const navigate = useNavigate();
  const [open, setOpen] = useState(false);
  const rootRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!open) return;
    function onPointerDown(event: PointerEvent) {
      if (!rootRef.current?.contains(event.target as Node)) setOpen(false);
    }
    function onKey(event: KeyboardEvent) {
      if (event.key === 'Escape') setOpen(false);
    }
    document.addEventListener('pointerdown', onPointerDown);
    document.addEventListener('keydown', onKey);
    return () => {
      document.removeEventListener('pointerdown', onPointerDown);
      document.removeEventListener('keydown', onKey);
    };
  }, [open]);

  const editItems: MenuItem[] = [
    {
      label: 'Cập nhật thông tin',
      hint: 'Tên, loại, tọa độ, diện tích, sức chứa, quy chuẩn',
      icon: 'edit',
      onSelect: () => navigate(ROUTES.areaEdit(area.code)),
    },
    { label: 'Điều chỉnh phân cấp', hint: 'Đổi khu vực cấp cha', icon: 'layers', onSelect: onChangeParent },
  ];
  const otherItems: MenuItem[] = [
    { label: 'Phân công nhân sự', hint: 'Giao cán bộ phụ trách theo ca trực', icon: 'users', onSelect: () => onOperation('staff') },
    { label: 'Gán dịch vụ', hint: 'Danh mục dịch vụ được phép tại khu vực', icon: 'list', onSelect: () => onOperation('services') },
    area.status === 'active'
      ? { label: 'Tạm ngưng khu vực', hint: 'Hạn chế bảng giá, hợp đồng, sản lượng mới', icon: 'pause', tone: 'danger', onSelect: () => onOperation('status') }
      : { label: 'Mở lại hoạt động', hint: 'Cho phép phát sinh giao dịch mới trở lại', icon: 'play', onSelect: () => onOperation('status') },
  ];

  const renderItem = (item: MenuItem) => (
    <button
      key={item.label}
      type="button"
      role="menuitem"
      className={['area-menu__item', item.tone && `area-menu__item--${item.tone}`, !item.onSelect && 'area-menu__item--disabled'].filter(Boolean).join(' ')}
      disabled={!item.onSelect}
      onClick={() => {
        setOpen(false);
        item.onSelect?.();
      }}
    >
      <Icon name={item.icon} className="area-menu__icon" />
      <span>
        <span className="area-menu__label">{item.label}</span>
        <span className="area-menu__hint">{item.hint}</span>
      </span>
    </button>
  );

  return (
    <div ref={rootRef} className="area-split">
      <button type="button" className="btn btn--primary area-split__main" aria-haspopup="menu" aria-expanded={open} onClick={() => setOpen((v) => !v)}>
        Chỉnh sửa
      </button>
      <button
        type="button"
        className="btn btn--primary area-split__toggle"
        aria-label="Mở thao tác chỉnh sửa"
        aria-haspopup="menu"
        aria-expanded={open}
        onClick={() => setOpen((v) => !v)}
      >
        <Icon name="chevron" />
      </button>
      {open && (
        <div className="area-menu" role="menu">
          {editItems.map(renderItem)}
          {/* Nhân viên Khai thác chỉ thấy "Cập nhật thông tin" và "Điều chỉnh phân cấp". */}
          {canManage && (
            <>
              <p className="area-menu__group">THAO TÁC KHU VỰC · TRƯỞNG PHÒNG KHAI THÁC</p>
              {otherItems.map(renderItem)}
            </>
          )}
        </div>
      )}
    </div>
  );
}
