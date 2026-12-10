import { useMemo, useState, type ReactNode } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { Button, ButtonLink } from '@/components/button/Button';
import { DraftBanner, DraftNote } from '@/components/draft/DraftStatus';
import { Icon } from '@/components/icon/Icon';
import { Dialog } from '@/components/feedback/Dialog';
import { Alert } from '@/components/feedback/Alert';
import { InputField } from '@/components/form/InputField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { useFormDraft } from '@/hooks/useFormDraft';
import { draftKeys, draftStore } from '@/lib/drafts/draftStore';
import { outputsApi } from '../api/outputsApi';
import { EvidenceInput, EvidenceList } from '../components/OutputEvidence';
import { LineFields } from '../components/OutputFormFields';
import { Facts, Notice, OutputHeader, Panel, RequestState } from '../components/OutputLayout';
import { LineBadge } from '../components/OutputStatus';
import { S3Card, ScopedRows } from '../components/OutputUnlockParts';
import { useOutputRequest } from '../hooks/useOutputRequest';
import type { OutputLine } from '../types/output';
import { outputError, outputMessage } from '../utils/outputErrors';
import { useOutputInput } from '../hooks/useOutputInput';
import { formatPeriod, outputQuantity } from '../utils/outputFormat';
import { formDate, toDraft, type OutputFields } from '../utils/outputForm';

/** Những gì đang điều chỉnh, giữ làm bản nháp; tệp chỉ giữ tên. */
type AdjustmentDraft = { fields: OutputFields; reason: string; fileName?: string };

export function OutputEditPage() {
  const id = useParams().id ?? '';
  const line = useOutputRequest(() => outputsApi.get(id), id);
  const data = !line.error && line.result?.id === id ? line.result : undefined;
  const special = data?.periodStatus === 'Adjusting';
  return <div className={special ? 'out-page out-s3' : 'out-page out-page--adjust'}>
    <RequestState {...line} />
    {data && (special && (data.inUnlockScope === false || data.areaSourceId)
      ? <SpecialOutputFrame current={data}>
        {data.inUnlockScope !== false && <S3Card title="Xác nhận lại dữ liệu tại khu vực" body>
          <div><ButtonLink to={`${ROUTES.outputSources}?source=${data.areaSourceId}`}>Kiểm tra phiên bản đã bàn giao</ButtonLink></div>
        </S3Card>}
      </SpecialOutputFrame>
      : data.periodStatus === 'Locked' || data.version === null || data.inUnlockScope === false
      ? <><OutputHeader title="Điều chỉnh sản lượng" actions={<ButtonLink to={ROUTES.outputDetail(id)} variant="secondary">Về chi tiết</ButtonLink>} />
        <Notice tone="warning">{data.inUnlockScope === false ? outputMessage('OUTPUT_UNLOCK_OUTSIDE_SCOPE') : 'Bản ghi hiện chỉ có thể xem.'}</Notice></>
      : data.areaSourceId
        ? <><OutputHeader title="Điều chỉnh sản lượng từ khu vực" actions={<ButtonLink to={ROUTES.outputDetail(id)} variant="secondary">Về chi tiết</ButtonLink>} />
          <Notice>Đối soát tại khu vực và tiếp nhận phiên bản đã được xác nhận lại để cập nhật dòng này.</Notice>
          <div><ButtonLink to={`${ROUTES.outputSources}?source=${data.areaSourceId}`}>Kiểm tra phiên bản đã bàn giao</ButtonLink></div></>
        : <Adjustment key={data.id} current={data} refresh={line.retry} special={special} />)}
  </div>;
}

function Adjustment({ current, refresh, special }: { current: OutputLine; refresh: () => void; special?: boolean }) {
  const navigate = useNavigate();
  const [fields, setFields] = useState<OutputFields>({
    serviceId: current.serviceId, areaId: current.areaId ?? '', unit: current.unit ?? '',
    quantity: String(current.quantity), performedAt: formDate(current.performedAt),
  });
  const [reason, setReason] = useState('');
  const [file, setFile] = useState<File>();
  const [fileName, setFileName] = useState<string>();
  const [review, setReview] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [staleVersion, setStaleVersion] = useState<number | null>();
  const stale = staleVersion === current.version;
  const previous: OutputFields = { serviceId: current.serviceId, areaId: current.areaId ?? '', unit: current.unit ?? '', quantity: String(current.quantity), performedAt: formDate(current.performedAt) };
  function change(patch: Partial<OutputFields>) { setFields(old => ({ ...old, ...patch })); setReview(false); }
  const version = current.version ?? 0;
  const formStore = useMemo(() => draftStore<AdjustmentDraft>(draftKeys.editOutput(current.id), () => version), [current.id, version]);
  const draft = useFormDraft({
    store: formStore,
    value: { fields, reason, fileName },
    dirty: !!reason || !!fileName || (Object.keys(previous) as (keyof OutputFields)[]).some(key => fields[key] !== previous[key]),
    enabled: !busy && !stale,
    onRestore: saved => { setFields(saved.fields); setReason(saved.reason); setFileName(saved.fileName); setReview(false); },
    onReset: () => { setFields(previous); setReason(''); setFile(undefined); setFileName(undefined); setReview(false); setError(''); },
  });
  const input = useOutputInput(current.contractId, fields, change, current.id, current.performedAt);
  const options = input.options;
  async function save() {
    if (!file || current.version === null || !input.ready || stale) return;
    await draft.flush();
    setBusy(true); setError('');
    try {
      await outputsApi.adjust(current.id, toDraft(fields, current.performedAt), current.version, reason.trim(), file);
      draft.done();
      navigate(ROUTES.outputDetail(current.id));
    } catch (failure) {
      setReview(false); setError(outputError(failure));
      if (typeof failure === 'object' && failure !== null && 'code' in failure && failure.code === 'OUTPUT_STALE') setStaleVersion(current.version);
    } finally { setBusy(false); }
  }
  if (special) return <SpecialOutputFrame current={current}>{(baseLine, baseRevision) => <>
    <DraftBanner draft={draft} disabled={busy} />
    {error && <Alert tone="danger" title={error}
      action={stale && <button className="out-s3-inline-action" onClick={refresh}>Tải phiên bản hiện hành</button>} />}
    <S3Card title={`Điều chỉnh ${current.code ?? 'sản lượng'}`} body>
      <RequestState error={input.error} retry={input.retry} />
      {options?.error && <Alert tone="warning" title={outputMessage(options.error)} />}
      <form onSubmit={event => { event.preventDefault(); if (reason.trim() && input.ready) void save(); }}>
        <fieldset disabled={busy || stale}>
          <div className="out-s3-fields">
            <InputField label={`Số lượng trước${baseRevision != null ? ` (v${baseRevision})` : ''}`}
              value={baseLine ? outputQuantity(baseLine.quantity, baseLine.unit) : '—'} disabled trailing={<Icon name="lock" size={16} />} />
            <InputField label="Số lượng sau" aria-label="Số lượng sau *" required inputMode="decimal" value={fields.quantity}
              changed={fields.quantity !== previous.quantity}
              hint={baseLine && fields.quantity.trim() && Number.isFinite(Number(fields.quantity))
                ? outputQuantity(Number(fields.quantity) - baseLine.quantity, current.unit) : undefined}
              onChange={event => change({ quantity: event.target.value })} />
            <InputField label="Lý do" aria-label="Lý do điều chỉnh *" required maxLength={1000} value={reason}
              onChange={event => setReason(event.target.value)} />
            <div className="field">
              <span className="field__label">Chứng từ <span className="field__required">*</span></span>
              <label className="field__box out-s3-file">{file?.name ?? fileName ?? 'Chọn chứng từ'}
                <input type="file" aria-label="Đính kèm căn cứ *" onChange={event => {
                  const selected = event.target.files?.[0]; setFile(selected); setFileName(selected?.name);
                }} />
              </label>
              {!file && fileName && <small>Chọn lại chứng từ từ bản nháp.</small>}
            </div>
          </div>
          <div className="out-s3-actions"><DraftNote draft={draft} />
            <ButtonLink to={ROUTES.outputDetail(current.id)} variant="secondary">Hủy</ButtonLink>
            <Button type="submit" disabled={!input.ready || !reason.trim() || !file || !fields.quantity.trim()}>Lưu điều chỉnh</Button>
          </div>
        </fieldset>
      </form>
    </S3Card>
  </>}</SpecialOutputFrame>;
  return <>
    <OutputHeader title="Điều chỉnh sản lượng" subtitle={`${current.code} · ${current.contractCode} · Kỳ ${formatPeriod(current.billingPeriod)}`}
      actions={<><DraftNote draft={draft} /><ButtonLink to={ROUTES.outputDetail(current.id)} variant="secondary">Hủy</ButtonLink>
        <Button type="submit" form="out-adjust" disabled={busy || stale || !input.ready}>Rà soát điều chỉnh</Button></>} />
    <DraftBanner draft={draft} disabled={busy} staleSummary={draft.stale && [
      `Số lượng: ${draft.stale.values.fields.quantity} ${draft.stale.values.fields.unit}`,
      `Thời điểm: ${draft.stale.values.fields.performedAt.replace('T', ' ')}`,
      draft.stale.values.reason && `Lý do: ${draft.stale.values.reason}`].filter(Boolean).join(' · ')} />
    {error && <Notice tone="danger">{error} {stale && <Button variant="secondary" onClick={refresh}>Tải phiên bản hiện hành</Button>}</Notice>}
    <div className="out-split">
      <form className="out-stack" id="out-adjust" onSubmit={event => { event.preventDefault(); if (reason.trim() && input.ready) setReview(true); }}>
        <fieldset disabled={busy || stale}>
        <Panel title="Dữ liệu sau điều chỉnh">
          <p className="out-scope-hint"><Icon name="clock" size={16} />Theo hợp đồng, phụ lục có hiệu lực và phân công · Giờ Việt Nam (UTC+7).</p>
          <RequestState error={input.error} retry={input.retry} />
          {input.options?.error && <Notice tone="warning">{outputMessage(input.options.error)}</Notice>}
          {input.notice && <Notice>{input.notice}</Notice>}
          <LineFields fields={fields} change={change} previous={previous} options={input.displayOptions} disabled={input.pending || !!input.error || !!options?.error} />
          <p className="out-muted">Đổi thời điểm sẽ kiểm tra lại dịch vụ và khu vực đang chọn.</p>
          {input.pending && <small role="status">Đang cập nhật dịch vụ và khu vực phù hợp…</small>}
        </Panel>
        <Panel title="Lý do và căn cứ">
          <label><span>Lý do điều chỉnh<span className="field__required"> *</span></span><textarea value={reason} maxLength={1000} rows={4} required onChange={e => { setReason(e.target.value); setReview(false); }} /></label>
          <EvidenceInput label="Đính kèm căn cứ *" file={file} missingName={fileName}
            change={value => { setFile(value); setFileName(value?.name); setReview(false); }} />
        </Panel>
        </fieldset>
      </form>
      <div className="out-stack">
        <Panel title="Bản ghi hiện hành"><Facts values={[
          ['Mã bản ghi', current.code], ['Phiên bản', `v${current.version}`], ['Số lượng', outputQuantity(current.quantity, current.unit)],
          ['Kỳ', formatPeriod(current.billingPeriod)], ['Xác nhận', <LineBadge status={current.status} />],
        ]} /><div className="out-comparison"><span>Số lượng sau điều chỉnh</span><strong>{outputQuantity(current.quantity, current.unit)} → {outputQuantity(Number(fields.quantity), fields.unit)}</strong></div></Panel>
        <Panel title="Nguồn và chứng từ"><Facts values={[
          ['Nguồn dữ liệu', current.sourceKind === 'Area' ? 'Dữ liệu khu vực' : 'Chứng từ vận hành'], ['Mã nguồn', current.sourceKey],
        ]} /><EvidenceList line={current.id} files={current.files} /></Panel>
      </div>
    </div>
    {review && <Dialog title="Đối chiếu trước khi lưu điều chỉnh" onClose={() => { if (!busy) setReview(false); }}
      actions={<><Button variant="secondary" disabled={busy} onClick={() => setReview(false)}>Quay lại</Button><Button disabled={busy || !input.ready || stale} onClick={save}>Lưu điều chỉnh</Button></>}>
      <Facts values={[
        ['Số lượng trước', outputQuantity(current.quantity, current.unit)], ['Số lượng sau', outputQuantity(Number(fields.quantity), fields.unit)],
        ['Dịch vụ sau', options?.services.find(x => x.id === fields.serviceId)?.label], ['Khu vực sau', options?.areas.find(x => x.id === fields.areaId)?.label],
        ['Thời điểm sau', fields.performedAt.replace('T', ' ')], ['Chứng từ', file?.name], ['Lý do', reason],
      ]} />
    </Dialog>}
  </>;
}

function SpecialOutputFrame({ current, children }: {
  current: OutputLine; children: ReactNode | ((baseLine: OutputLine | undefined, baseRevision: number | undefined) => ReactNode);
}) {
  const context = useOutputRequest(async () => {
    const [index, period] = await Promise.all([
      outputsApi.history(current.periodId, current.id),
      outputsApi.period(current.periodId).catch(() => undefined),
    ]);
    const after = period?.lines.filter(line => line.inUnlockScope) ??
      (current.inUnlockScope === false ? [] : [current]);
    const before = index.latestVersionId && after.length ? await outputsApi.versionDetail(
      current.periodId, index.latestVersionId, period ? '' : current.id,
    ) : undefined;
    return { after, before: before?.lines.filter(line => after.some(item => item.id === line.id)) ?? [], version: before?.version };
  }, current.id);
  const title = `${current.contractCode} · Kỳ ${formatPeriod(current.billingPeriod)}`;
  return <>
    <OutputHeader title={title} subtitle={current.customer} trail={`Kỳ sản lượng / ${title}`}
      badge={<StatusBadge tone="warning" label="Đang mở khóa đặc biệt" />}
      actions={<ButtonLink to={ROUTES.outputPeriod(current.periodId)} variant="secondary">Về kỳ sản lượng</ButtonLink>} />
    {current.inUnlockScope === false ? <Alert tone="danger" title={outputMessage('OUTPUT_UNLOCK_OUTSIDE_SCOPE')} />
      : <Alert tone="warning" title="Kỳ đang mở khóa đặc biệt">
        Chỉ điều chỉnh được bản ghi trong phạm vi đã duyệt. Hệ thống ghi lại giá trị trước và sau.
      </Alert>}
    <RequestState {...context} />
    {context.result && <S3Card title="Bản ghi được phép điều chỉnh" subtitle="Phạm vi theo quyết định Ban Giám đốc">
      {context.result.before.length ? <ScopedRows before={context.result.before} after={context.result.after} baseRevision={context.result.version?.revision}
        selected={current.id} lineLink={line => ROUTES.outputEdit(line.id)} />
        : <div className="out-s3-card__body"><p>Chưa có bản ghi được phép điều chỉnh trong phạm vi xem của bạn.</p></div>}
    </S3Card>}
    {typeof children === 'function' ? children(context.result?.before.find(line => line.id === current.id), context.result?.version?.revision) : children}
  </>;
}
