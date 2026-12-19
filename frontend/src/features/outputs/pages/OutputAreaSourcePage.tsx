import { useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { ROUTES } from '@/constants/routes';
import { outputsApi } from '../api/outputsApi';
import { AreaSourceTable } from '../components/AreaSourceTable';
import { EntryTabs } from '../components/OutputEntryTabs';
import { Facts, Notice, OutputHeader, Panel, RequestState } from '../components/OutputLayout';
import { useOutputRequest } from '../hooks/useOutputRequest';
import type { AreaSource } from '../types/output';
import { outputError } from '../utils/outputErrors';
import { formatPeriod, outputDate, outputQuantity } from '../utils/outputFormat';

export function OutputAreaSourcePage() {
  const source = useOutputRequest(outputsApi.sources);
  const { can } = useAuth();
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const [selected, setSelected] = useState<AreaSource>();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const focus = params.get('source');
  const rows = source.result ?? [];
  const detail = source.pending || source.error ? undefined : rows.find(row => row.id === focus);

  async function receive(row: AreaSource) {
    setBusy(true);
    setError('');
    try {
      const line = await outputsApi.receiveSource(row);
      navigate(ROUTES.outputDetail(line.id));
    } catch (failure) {
      setError(outputError(failure));
      setSelected(undefined);
      source.retry();
    } finally { setBusy(false); }
  }

  function download(row: AreaSource) {
    setError('');
    outputsApi.downloadSource(row).catch(failure => setError(outputError(failure)));
  }

  return <div className="out-page">
    <OutputHeader title={focus ? 'Chi tiết nguồn khu vực' : 'Tiếp nhận dữ liệu khu vực'} trail="Tiếp nhận dữ liệu khu vực"
      subtitle={detail && `${detail.reference} · Phiên bản ${detail.revision}`}
      actions={focus ? <>
        <ButtonLink to={ROUTES.outputSources} variant="ghost">Quay lại nguồn dữ liệu</ButtonLink>
        {detail && <>
          <Button variant="secondary" disabled={busy} onClick={() => download(detail)}>Tải chứng từ</Button>
          {detail.outputId && <ButtonLink to={ROUTES.outputDetail(detail.outputId)} variant="secondary">Xem sản lượng</ButtonLink>}
          {(!detail.outputId || can('outputs.adjust')) && <Button disabled={busy}
            onClick={() => { setError(''); setSelected(detail); }}>{detail.outputId ? 'Cập nhật phiên bản' : 'Tiếp nhận'}</Button>}
        </>}
      </> : <ButtonLink to={ROUTES.outputs} variant="secondary">Về danh sách</ButtonLink>} />
    {!focus && <EntryTabs sources />}
    <Panel title="Nguồn dữ liệu khu vực">
      <RequestState {...source} />
      {error && <Notice tone="danger">{error}</Notice>}
      {!source.pending && !source.error && (focus ? detail ? <>
        <Facts wide values={[
          ['Mã dòng nguồn', detail.reference], ['Phiên bản', String(detail.revision)],
          ['Khách hàng', detail.customer], ['Hợp đồng', detail.contractCode],
          ['Dịch vụ', detail.service], ['Khu vực', detail.areaName],
          ['Sản lượng', outputQuantity(detail.quantity, detail.unit)], ['Kỳ', formatPeriod(detail.billingPeriod)],
          ['Thời điểm thực hiện', outputDate(detail.performedAt)], ['Người bàn giao', detail.confirmedBy],
          ['Thời điểm bàn giao', outputDate(detail.confirmedAt)],
        ]} />
        {detail.locked && <p>Kỳ đã khóa</p>}
      </> : <p>Dòng nguồn chưa có phiên bản mới để tiếp nhận.</p> : rows.length
        ? <AreaSourceTable rows={rows} />
        : <p>Chưa có dữ liệu đã bàn giao cần tiếp nhận trong phạm vi phụ trách.</p>)}
    </Panel>
    {selected && <Dialog title={selected.outputId ? 'Tiếp nhận bản xác nhận lại' : 'Tiếp nhận sản lượng đã xác nhận'}
      onClose={() => { if (!busy) setSelected(undefined); }}
      actions={<><Button variant="secondary" disabled={busy} onClick={() => setSelected(undefined)}>Hủy</Button>
        <Button disabled={busy} onClick={() => receive(selected)}>{selected.outputId ? 'Cập nhật dòng hiện có' : 'Ghi vào kỳ sản lượng'}</Button></>}>
      <Facts values={[
        ['Nguồn', `${selected.reference} · v${selected.revision}`], ['Hợp đồng', selected.contractCode],
        ['Dịch vụ', selected.service], ['Sản lượng', outputQuantity(selected.quantity, selected.unit)],
        ['Thời điểm thực hiện', outputDate(selected.performedAt)], ['Kỳ', formatPeriod(selected.billingPeriod)],
      ]} />
    </Dialog>}
  </div>;
}
