import { useState, type FormEvent } from 'react';
import { Button } from '@/components/button/Button';
import { outputsApi } from '@/features/outputs/api/outputsApi';
import { AreaSourceTable } from '@/features/outputs/components/AreaSourceTable';
import { EvidenceInput } from '@/features/outputs/components/OutputEvidence';
import { ChoiceField, LineFields } from '@/features/outputs/components/OutputFormFields';
import { Notice, Panel, RequestState } from '@/features/outputs/components/OutputLayout';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import type { AreaSource } from '@/features/outputs/types/output';
import { outputError } from '@/features/outputs/utils/outputErrors';
import { formDate, toDraft, type OutputFields } from '@/features/outputs/utils/outputForm';
import type { Area } from '../types/area';

export function AreaOutputHandovers({ area }: { area: Area }) {
  const query = useOutputRequest(() => outputsApi.handovers(area.id), area.id);
  const [editing, setEditing] = useState<AreaSource | null>();
  const [error, setError] = useState('');
  const [saved, setSaved] = useState('');
  const latest = query.result ?? [];

  function download(source: AreaSource) {
    setError('');
    outputsApi.downloadSource(source, area.id).catch(failure => setError(outputError(failure)));
  }

  return <div className="out-page">
    <Panel title="Bàn giao sản lượng khu vực">
      <div className="out-actions">
        <Button disabled={editing !== undefined || query.pending || !!query.error} onClick={() => { setSaved(''); setEditing(null); }}>
          Bàn giao chứng từ đã ký
        </Button>
      </div>
      <RequestState {...query} />
      {saved && <Notice tone="success">{saved}</Notice>}
      {error && <Notice tone="danger">{error}</Notice>}
      {!query.pending && !query.error && (latest.length === 0 ? <p>Chưa có dòng sản lượng đã bàn giao.</p>
        : <AreaSourceTable rows={latest} download={download} action={source => <>
          <small>{source.receivedRevision === source.revision ? 'Đã tiếp nhận' : 'Chờ tiếp nhận'}</small>
          {!source.locked && <Button variant="secondary" disabled={editing !== undefined}
            onClick={() => { setSaved(''); setEditing(source); }}>Bàn giao bản xác nhận lại</Button>}
        </>} />)}
    </Panel>
    {editing !== undefined && <HandoverForm area={area} previous={editing}
      cancel={() => setEditing(undefined)}
      complete={source => {
        setEditing(undefined);
        setSaved(`Đã bàn giao ${source.reference} · phiên bản ${source.revision}.`);
        query.retry();
      }} />}
  </div>;
}

function HandoverForm({ area, previous, cancel, complete }: {
  area: Area; previous: AreaSource | null; cancel: () => void; complete: (source: AreaSource) => void;
}) {
  const options = useOutputRequest(() => outputsApi.handoverOptions(area.id), area.id);
  const [contractId, setContract] = useState(previous?.contractId ?? '');
  const [reference, setReference] = useState(previous?.reference ?? '');
  const [areaCode, setAreaCode] = useState(previous?.areaCode ?? area.code);
  const [areaName, setAreaName] = useState(previous?.areaName ?? area.name);
  const [fields, setFields] = useState<OutputFields>({
    areaId: area.id, serviceId: previous?.serviceId ?? '', unit: previous?.unit ?? '',
    quantity: previous ? String(previous.quantity) : '', performedAt: formDate(previous?.performedAt ?? null),
  });
  const [reason, setReason] = useState('');
  const [confirmed, setConfirmed] = useState(false);
  const [file, setFile] = useState<File>();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!file || !confirmed) return;
    setBusy(true);
    setError('');
    try {
      const { serviceId, quantity, unit, performedAt } = toDraft(fields, previous?.performedAt);
      const source = await outputsApi.handOver(area.id, {
        contractId, reference, areaCode, areaName, serviceId, quantity, unit, performedAt,
        confirmed, revision: previous?.revision, reason: previous ? reason : undefined,
      }, file, previous?.id);
      complete(source);
    } catch (failure) { setError(outputError(failure)); }
    finally { setBusy(false); }
  }

  return <Panel title={previous ? 'Bàn giao phiên bản xác nhận lại' : 'Bàn giao dữ liệu đã đối soát'}>
    <RequestState {...options} />
    {error && <Notice tone="danger">{error}</Notice>}
    <form onSubmit={submit}>
      <fieldset disabled={busy || options.pending || !!options.error} className="out-stack">
        <div className="out-grid out-grid--two">
          {previous ? <p>Hợp đồng {previous.contractCode} · {previous.customer}</p>
            : <ChoiceField label="Hợp đồng" value={contractId} required onChange={setContract}
              choices={(options.result?.contracts ?? []).map(c => ({ id: c.id, label: `${c.code} · ${c.customer}` }))} />}
          <label>Mã dòng chứng từ *<input required maxLength={120} readOnly={!!previous}
            value={reference} onChange={event => setReference(event.target.value)} /></label>
          <label>Mã khu vực khi phát sinh *<input required maxLength={50} value={areaCode}
            onChange={event => setAreaCode(event.target.value)} /></label>
          <label>Tên khu vực khi phát sinh *<input required maxLength={200} value={areaName}
            onChange={event => setAreaName(event.target.value)} /></label>
        </div>
        <LineFields fixedArea fields={fields} options={options.result} change={patch => setFields(current => ({ ...current, ...patch }))} />
        {previous && <label>Lý do xác nhận lại *<textarea required maxLength={1000}
          value={reason} onChange={event => setReason(event.target.value)} /></label>}
        <EvidenceInput label="Đính kèm chứng từ có chữ ký *" file={file} change={setFile} />
        <label><input type="checkbox" required checked={confirmed} onChange={event => setConfirmed(event.target.checked)} />
          {' '}Tôi đã đối soát số liệu với chứng từ và ký xác nhận phiên bản này.</label>
      </fieldset>
      <div className="out-actions out-actions--right">
        <Button variant="secondary" disabled={busy} onClick={cancel}>Hủy</Button>
        <Button type="submit" disabled={busy || options.pending || !!options.error}>Xác nhận bàn giao</Button>
      </div>
    </form>
  </Panel>;
}
