import { useEffect, useRef, useState, type FormEvent } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { useSession } from '@/app/providers/SessionProvider';
import { Button } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Pagination } from '@/components/data-table/Pagination';
import { Alert } from '@/components/feedback/Alert';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import type { SignOutReason } from '@/lib/auth/signOutNotice';
import { formatDateTime } from '@/utils/format';
import { ApiError } from '../api/contractHttp';
import { signingApi } from '../api/signingApi';
import type { SigningInboxItem, SigningInboxPage as InboxResult } from '../types/signing';
import { documentBadge, documentErrorMessage, SIGNING_BADGES } from '../utils/documentPresentation';
import './Contracts.css';
import './SigningInbox.css';

const PAGE_SIZES = [10, 20] as const;
const REFRESH_INTERVAL_MS = 20000;
const SESSION_REASONS: SignOutReason[] = ['expired', 'password-changed', 'locked', 'disabled', 'permissions-changed'];

function readyToSign(row: SigningInboxItem) {
  return row.canSign && !!row.customerSignedAt && row.sessionStatus === 'Signing' && Date.parse(row.expiresAt) > Date.now();
}

function waitingBadge(row: SigningInboxItem) {
  if (!['PendingSend', 'Signing'].includes(row.sessionStatus)) return SIGNING_BADGES[row.sessionStatus];
  if (Date.parse(row.expiresAt) <= Date.now()) return { label: 'Hết hạn ký', tone: 'danger' as const };
  if (!row.customerSignedAt) return { label: 'Chờ khách hàng', tone: 'warning' as const };
  return { label: readyToSign(row) ? 'Chờ bạn ký' : 'Chưa thể ký', tone: 'info' as const };
}

export function SigningInboxPage() {
  const { user } = useAuth();
  const { endSession } = useSession();
  const [params, setParams] = useSearchParams();
  const rawPage = Number(params.get('page'));
  const page = Number.isSafeInteger(rawPage) && rawPage > 0 ? rawPage : 1;
  const rawSize = Number(params.get('size'));
  const size = (PAGE_SIZES as readonly number[]).includes(rawSize) ? rawSize : PAGE_SIZES[0];
  const keyword = (params.get('q') ?? '').slice(0, 100);
  const ready = params.get('ready') === 'true';
  const [draft, setDraft] = useState(keyword);
  const [result, setResult] = useState<InboxResult | null>(null);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState('');
  const [actionError, setActionError] = useState('');
  const [opening, setOpening] = useState<string | null>(null);
  const refresh = useRef<() => void>(() => undefined);
  const linkRequest = useRef<AbortController | null>(null);
  const currentUser = useRef(user?.id);
  currentUser.current = user?.id;

  function sessionEnded(error: unknown) {
    if (!(error instanceof ApiError) || error.status !== 401) return false;
    const reason = error.details.sessionStatus as SignOutReason;
    endSession(SESSION_REASONS.includes(reason) ? reason : 'expired');
    return true;
  }
  const onSessionEnded = useRef(sessionEnded);
  onSessionEnded.current = sessionEnded;

  useEffect(() => setDraft(keyword), [keyword]);
  useEffect(() => {
    setOpening(null);
    setActionError('');
    return () => { linkRequest.current?.abort(); linkRequest.current = null; };
  }, [user?.id]);

  useEffect(() => {
    let active = true;
    let inFlight = false;
    let controller: AbortController | null = null;
    setResult(null);
    setLoadError('');
    setLoading(true);
    if (!user) return;

    async function load() {
      if (!active || inFlight) return;
      inFlight = true;
      controller = new AbortController();
      setLoading(true);
      try {
        const next = await signingApi.inbox({ page, size, keyword, ready: ready || undefined }, controller.signal);
        if (!active) return;
        // The last row can disappear after a signature; return to the last valid page.
        const lastPage = Math.max(1, Math.ceil(next.total / size));
        if (page > lastPage) {
          setParams(previous => { const nextParams = new URLSearchParams(previous); nextParams.set('page', String(lastPage)); return nextParams; }, { replace: true });
          return;
        }
        setResult(next);
        setLoadError('');
      } catch (error) {
        if (!active || controller.signal.aborted) return;
        if (!onSessionEnded.current(error)) {
          setResult(null);
          setLoadError(error instanceof ApiError && error.status === 403
            ? 'Bạn không còn quyền xem danh sách hồ sơ chờ ký.'
            : 'Không thể tải dữ liệu mới nhất. Hãy thử tải lại; điều kiện tìm kiếm vẫn được giữ.');
        }
      } finally {
        inFlight = false;
        if (active) setLoading(false);
      }
    }
    refresh.current = () => void load();
    const onVisible = () => { if (document.visibilityState !== 'hidden') void load(); };
    void load();
    window.addEventListener('focus', onVisible);
    document.addEventListener('visibilitychange', onVisible);
    const timer = window.setInterval(onVisible, REFRESH_INTERVAL_MS);
    return () => {
      active = false;
      controller?.abort();
      refresh.current = () => undefined;
      window.clearInterval(timer);
      window.removeEventListener('focus', onVisible);
      document.removeEventListener('visibilitychange', onVisible);
    };
  }, [page, size, keyword, ready, user?.id, setParams]);

  function update(patch: { page?: number; size?: number; keyword?: string; ready?: boolean }) {
    const next = new URLSearchParams();
    if (patch.ready ?? ready) next.set('ready', 'true');
    const nextKeyword = patch.keyword ?? keyword;
    const nextSize = patch.size ?? size;
    const nextPage = patch.page ?? 1;
    if (nextKeyword) next.set('q', nextKeyword);
    if (nextSize !== PAGE_SIZES[0]) next.set('size', String(nextSize));
    if (nextPage > 1) next.set('page', String(nextPage));
    setActionError('');
    setParams(next);
  }

  function search(event: FormEvent) {
    event.preventDefault();
    if (draft.trim() === keyword && page === 1) refresh.current();
    else update({ keyword: draft.trim() });
  }

  async function openSigning(row: SigningInboxItem) {
    if (linkRequest.current || !readyToSign(row)) return;
    const controller = new AbortController();
    const signerId = user?.id;
    linkRequest.current = controller;
    setOpening(row.sessionId);
    setActionError('');
    try {
      const response = await signingApi.signingLink(row.sessionId, controller.signal);
      if (controller.signal.aborted || currentUser.current !== signerId) return;
      const url = new URL(response.url, window.location.origin);
      if (!['http:', 'https:'].includes(url.protocol) || url.username || url.password
        || !/^\/api\/v1\/signing\/public\/[a-f0-9]{64}$/i.test(url.pathname) || url.search || url.hash) {
        throw new Error('Invalid signing destination');
      }
      window.location.assign(url.href);
    } catch (error) {
      if (controller.signal.aborted || currentUser.current !== signerId) return;
      if (!onSessionEnded.current(error)) {
        setActionError(error instanceof ApiError && [403, 404, 409, 410].includes(error.status)
          ? 'Phiên ký hoặc quyền ký đã thay đổi. Danh sách đang được cập nhật; hãy kiểm tra lại hồ sơ trước khi ký.'
          : error instanceof ApiError ? documentErrorMessage(error) : 'Chưa thể mở trang ký. Hãy tải lại danh sách và thử lại.');
        refresh.current();
      }
    } finally {
      if (linkRequest.current === controller) {
        linkRequest.current = null;
        setOpening(null);
      }
    }
  }

  const columns: Column<SigningInboxItem>[] = [
    { key: 'code', header: 'Mã hồ sơ', width: 140, render: row => <span className="contract-list__stack"><Link className="contract-list__code" to={ROUTES.signingProgress(row.code, row.documentType)} state={{ fromSigningInbox: true }} aria-label={`Xem tiến độ ký ${row.code}`}>{row.code}</Link><small>{row.documentType === 'appendix' ? 'Phụ lục hợp đồng' : row.documentType === 'exit' ? 'Văn bản hủy ngang/chấm dứt' : 'Hợp đồng'}</small></span> },
    { key: 'title', header: 'Hồ sơ · khách hàng', render: row => <span className="contract-list__stack"><span>{row.title}</span><small>{row.customerName}</small><small>Người gửi: {row.requestedByName}</small></span> },
    { key: 'sent', header: 'Gửi ký · hết hạn', width: 180, render: row => <span className="contract-list__stack"><span>{formatDateTime(row.sentAt)}</span><small>Hạn: {formatDateTime(row.expiresAt)}</small></span> },
    { key: 'status', header: 'Trạng thái', width: 170, render: row => <span className="contract-list__stack"><StatusBadge {...waitingBadge(row)} /><small>{documentBadge(row.status).label}</small>{row.customerSignedAt && <small>Khách đã ký: {formatDateTime(row.customerSignedAt)}</small>}</span> },
    { key: 'actions', header: 'Thao tác', width: 150, align: 'end', render: row => <Button disabled={!readyToSign(row) || loading || !!opening} aria-label={`Ký ngay ${row.code}`} onClick={() => void openSigning(row)}>{opening === row.sessionId ? 'Đang mở…' : 'Ký ngay'}</Button> },
  ];

  return <>
    <nav className="breadcrumb" aria-label="Đường dẫn"><span>Hợp đồng</span><span className="breadcrumb__separator">/</span><span className="breadcrumb__current" aria-current="page">Hồ sơ chờ ký</span></nav>
    <div className="page-header"><div className="page-header__title"><h1>Hồ sơ chờ ký</h1><p>Hợp đồng và phụ lục được giao cho bạn ký đại diện công ty. Bạn ký sau khi khách hàng hoàn tất ký.</p></div><div className="page-header__actions"><Button variant="secondary" disabled={loading || !!opening} onClick={() => refresh.current()}>Làm mới</Button></div></div>
    <form className="contract-filters" role="search" onSubmit={search}><label className="contract-filters__search"><Icon name="search" /><span className="visually-hidden">Từ khóa</span><input type="search" value={draft} maxLength={100} placeholder="Tìm theo mã, tiêu đề hoặc khách hàng" onChange={event => setDraft(event.target.value)} /></label><label className="contract-filters__select"><span className="visually-hidden">Trạng thái ký</span><select value={ready ? 'ready' : ''} onChange={event => update({ ready: event.target.value === 'ready' })}><option value="">Tất cả hồ sơ chờ ký</option><option value="ready">Chờ tôi ký</option></select><Icon name="chevron" /></label><Button type="submit">Tìm kiếm</Button>{(keyword || ready) && <Button variant="ghost" onClick={() => update({ keyword: '', ready: false })}>Xóa bộ lọc</Button>}</form>
    {actionError && <Alert tone="warning" title="Chưa thể mở trang ký" action={<button type="button" className="alert__link" onClick={() => refresh.current()}>Tải lại danh sách</button>}>{actionError}</Alert>}
    <section className="contract-results" aria-busy={loading}>
      <div className="contract-results__header"><h2>{result ? `${result.total} hồ sơ` : loading ? 'Đang tải danh sách…' : 'Danh sách hồ sơ chờ ký'}</h2><p>Chỉ gồm hồ sơ mà bạn là người ký được chỉ định.{loading && result ? ' Đang cập nhật…' : ''}</p></div>
      {loadError && <div className="contract-results__message"><Alert tone="danger" title="Không thể tải danh sách hồ sơ" action={<button type="button" className="alert__link" onClick={() => refresh.current()}>Tải lại</button>}>{loadError}</Alert></div>}
      {result && !loadError && result.items.length === 0 && <div className="contract-empty"><span className="contract-empty__icon"><Icon name="inbox" /></span><h3>{keyword ? 'Không có hồ sơ đáp ứng điều kiện tìm kiếm' : 'Chưa có hồ sơ chờ bạn ký'}</h3><p>{keyword ? 'Thay đổi hoặc xóa từ khóa để tìm kiếm lại.' : 'Hồ sơ được giao cho bạn ký sẽ hiển thị ở đây, kể cả khi đang chờ khách hàng ký.'}</p>{keyword && <Button variant="secondary" onClick={() => update({ keyword: '' })}>Xóa bộ lọc</Button>}</div>}
      {result && !loadError && result.items.length > 0 && <div className="signing-inbox__table" tabIndex={0} role="region" aria-label="Danh sách hồ sơ chờ ký"><DataTable columns={columns} rows={result.items} rowKey={row => row.sessionId} /></div>}
    </section>
    {result && !loadError && result.total > 0 && <Pagination page={result.page} total={result.total} size={result.size} sizes={PAGE_SIZES} unit="hồ sơ" disabled={loading} onPageChange={next => update({ page: next })} onSizeChange={next => update({ size: next })} />}
  </>;
}
