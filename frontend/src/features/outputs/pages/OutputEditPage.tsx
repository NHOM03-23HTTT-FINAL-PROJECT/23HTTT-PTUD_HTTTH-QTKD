import { useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { Button, ButtonLink } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { ROUTES } from '@/constants/routes';
import { outputsApi } from '../api/outputsApi';
import { EvidenceInput, EvidenceList } from '../components/OutputEvidence';
import { LineFields } from '../components/OutputFormFields';
import { Facts, Notice, OutputHeader, Panel, RequestState } from '../components/OutputLayout';
import { LineBadge } from '../components/OutputStatus';
import { useOutputRequest } from '../hooks/useOutputRequest';
import type { OutputLine, OutputOptions } from '../types/output';
import { outputError } from '../utils/outputErrors';
import { formatPeriod, outputQuantity } from '../utils/outputFormat';
import { formDate, toDraft, type OutputFields } from '../utils/outputForm';

export function OutputEditPage() {
  const id = useParams().id ?? '';
  const line = useOutputRequest(() => outputsApi.get(id), id);
  const options = useOutputRequest(outputsApi.options);
  const data = !line.error && line.result?.id === id ? line.result : undefined;
  return <div className="out-page">
    <RequestState {...line} />
    <RequestState error={options.error} retry={options.retry} />
    {data && (data.periodStatus === 'Locked' || data.version === null
      ? <><OutputHeader title="Điều chỉnh sản lượng" actions={<ButtonLink to={ROUTES.outputDetail(id)} variant="secondary">Về chi tiết</ButtonLink>} />
        <Notice tone="warning">Bản ghi hiện chỉ có thể xem.</Notice></>
      : data.areaSourceId
        ? <><OutputHeader title="Điều chỉnh sản lượng từ khu vực" actions={<ButtonLink to={ROUTES.outputDetail(id)} variant="secondary">Về chi tiết</ButtonLink>} />
          <Notice>Đối soát tại khu vực và tiếp nhận phiên bản đã được xác nhận lại để cập nhật dòng này.</Notice>
          <div><ButtonLink to={`${ROUTES.outputSources}?source=${data.areaSourceId}`}>Kiểm tra phiên bản đã bàn giao</ButtonLink></div></>
        : <Adjustment key={data.id} current={data} options={options.result} refresh={line.retry} />)}
  </div>;
}

function Adjustment({ current, options, refresh }: { current: OutputLine; options?: OutputOptions; refresh: () => void }) {
  const navigate = useNavigate();
  const [fields, setFields] = useState<OutputFields>({
    serviceId: current.serviceId, areaId: current.areaId ?? '', unit: current.unit ?? '',
    quantity: String(current.quantity), performedAt: formDate(current.performedAt),
  });
  const [reason, setReason] = useState('');
  const [file, setFile] = useState<File>();
  const [review, setReview] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [staleVersion, setStaleVersion] = useState<number | null>();
  const stale = staleVersion === current.version;
  async function save() {
    if (!file || current.version === null) return;
    setBusy(true); setError('');
    try {
      await outputsApi.adjust(current.id, toDraft(fields, current.performedAt), current.version, reason.trim(), file);
      navigate(ROUTES.outputDetail(current.id));
    } catch (failure) {
      setReview(false); setError(outputError(failure));
      if (typeof failure === 'object' && failure !== null && 'code' in failure && failure.code === 'OUTPUT_STALE') setStaleVersion(current.version);
    } finally { setBusy(false); }
  }
  return <>
    <OutputHeader title="Điều chỉnh sản lượng" subtitle={`${current.code} · ${current.contractCode} · Kỳ ${formatPeriod(current.billingPeriod)}`}
      actions={<><ButtonLink to={ROUTES.outputDetail(current.id)} variant="secondary">Hủy</ButtonLink>
        <Button type="submit" form="out-adjust" disabled={busy || stale}>Rà soát điều chỉnh</Button></>} />
    {error && <Notice tone="danger">{error} {stale && <Button variant="secondary" onClick={refresh}>Tải phiên bản hiện hành</Button>}</Notice>}
    <div className="out-split">
      <form className="out-stack" id="out-adjust" onSubmit={event => { event.preventDefault(); if (reason.trim()) setReview(true); }}>
        <Panel title="Dữ liệu sau điều chỉnh"><LineFields fields={fields} change={patch => setFields(old => ({ ...old, ...patch }))} options={options} /></Panel>
        <Panel title="Lý do và căn cứ">
          <label>Lý do điều chỉnh *<textarea value={reason} maxLength={1000} rows={4} required onChange={e => setReason(e.target.value)} /></label>
          <EvidenceInput label="Đính kèm căn cứ *" file={file} change={setFile} />
        </Panel>
      </form>
      <div className="out-stack">
        <Panel title="Bản ghi hiện hành"><Facts values={[
          ['Mã bản ghi', current.code], ['Phiên bản', `v${current.version}`], ['Số lượng', outputQuantity(current.quantity, current.unit)],
          ['Kỳ', formatPeriod(current.billingPeriod)], ['Xác nhận', <LineBadge status={current.status} />],
        ]} /></Panel>
        <Panel title="Nguồn và chứng từ"><p>{current.sourceKey}</p><EvidenceList line={current.id} files={current.files} /></Panel>
      </div>
    </div>
    {review && <Dialog title="Đối chiếu trước khi lưu điều chỉnh" onClose={() => { if (!busy) setReview(false); }}
      actions={<><Button variant="secondary" disabled={busy} onClick={() => setReview(false)}>Quay lại</Button><Button disabled={busy} onClick={save}>Lưu điều chỉnh</Button></>}>
      <Facts values={[
        ['Số lượng trước', outputQuantity(current.quantity, current.unit)], ['Số lượng sau', outputQuantity(Number(fields.quantity), fields.unit)],
        ['Dịch vụ sau', options?.services.find(x => x.id === fields.serviceId)?.label], ['Khu vực sau', options?.areas.find(x => x.id === fields.areaId)?.label],
        ['Thời điểm sau', fields.performedAt.replace('T', ' ')], ['Chứng từ', file?.name], ['Lý do', reason],
      ]} />
    </Dialog>}
  </>;
}
