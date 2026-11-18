import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Pagination } from '@/components/data-table/Pagination';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { formatDate } from '@/utils/format';
import { appendicesApi } from '../api/appendicesApi';
import type { AppendixPage } from '../types/appendix';
import { documentBadge, documentErrorMessage } from '../utils/documentPresentation';
import './RelatedAppendices.css';

/** Quan hệ hồ sơ lấy từ API, không suy ra phụ lục từ mã hồ sơ. */
export function RelatedAppendices({ code }: { code: string }) {
  const [page, setPage] = useState(1);
  const [result, setResult] = useState<AppendixPage | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [loading, setLoading] = useState(true);
  const [retry, setRetry] = useState(0);
  useEffect(() => { setPage(1); }, [code]);
  useEffect(() => {
    const controller = new AbortController();
    setLoading(true); setError(null); setResult(null);
    appendicesApi.list({ parentCode: code, page, size: 10 }, controller.signal)
      .then(data => { if (!controller.signal.aborted) setResult(data); })
      .catch(cause => { if (!controller.signal.aborted) setError(cause); })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [code, page, retry]);
  return <section className="contract-card contract-section" aria-busy={loading}>
    <h2>Phụ lục hợp đồng</h2>
    {loading && <p className="contract-loading">Đang tải phụ lục…</p>}
    {!!error && <Alert tone="danger" title="Chưa tải được phụ lục" action={<Button variant="ghost" onClick={() => setRetry(value => value + 1)}>Thử lại</Button>}>{documentErrorMessage(error)}</Alert>}
    {result && (result.items.length ? <>
      <div className="contract-list__stack">
        {result.items.map(item => {
          const badge = documentBadge(item.status);
          return <Link className="related-appendices__item" key={item.id} to={ROUTES.appendixDetail(item.code)}>
            <span className="related-appendices__title">{item.code} · {item.title}</span>
            <p>{formatDate(item.effectiveFrom)} – {formatDate(item.endDate)} · <StatusBadge {...badge} /></p>
          </Link>;
        })}
      </div>
      <Pagination page={result.page} size={result.size} total={result.total} sizes={[10]} unit="phụ lục" disabled={loading} onPageChange={setPage} onSizeChange={() => {}} />
    </> : <p>Chưa có phụ lục trong phạm vi truy cập của bạn.</p>)}
  </section>;
}
