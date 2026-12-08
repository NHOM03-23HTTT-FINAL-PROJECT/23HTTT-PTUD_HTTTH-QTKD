import { useState, type FormEvent } from 'react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { Button, ButtonLink } from '@/components/button/Button';
import { DraftBanner, DraftNote } from '@/components/draft/DraftStatus';
import { Alert } from '@/components/feedback/Alert';
import { InputField } from '@/components/form/InputField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { useFormDraft } from '@/hooks/useFormDraft';
import { draftKeys, draftStore } from '@/lib/drafts/draftStore';
import { outputsApi } from '../api/outputsApi';
import { OutputHeader, RequestState } from '../components/OutputLayout';
import { OutputActionError, PaymentReferences, S3Card, UnlockLines } from '../components/OutputUnlockParts';
import { useOutputRequest } from '../hooks/useOutputRequest';
import type { UnlockFields, UnlockForm, UnlockPreview } from '../types/unlock';
import { outputError } from '../utils/outputErrors';
import { formatPeriod } from '../utils/outputFormat';

const fields: [keyof UnlockFields, string][] = [
  ['discrepancy', 'Nội dung sai lệch'], ['reason', 'Lý do'], ['basis', 'Căn cứ điều chỉnh'],
  ['scope', 'Phạm vi dự kiến thay đổi'], ['impact', 'Ảnh hưởng dự kiến'],
];

export function OutputUnlockFormPage() {
  const id = useParams().id ?? '';
  const [params] = useSearchParams();
  const query = useOutputRequest(() => outputsApi.unlockPreview(id), id);
  const preview = query.result;
  const line = preview?.lines[0];
  const period = line ? `${line.contractCode} · Kỳ ${formatPeriod(line.billingPeriod)}` : '';
  return <div className="out-page out-s3">
    <OutputHeader title={period ? `Lập đề nghị mở khóa · ${period}` : 'Lập đề nghị mở khóa kỳ sản lượng'}
      subtitle={preview && 'Kỳ vẫn Đã khóa cho đến khi Ban Giám đốc chấp thuận và Trưởng phòng thực hiện mở khóa'}
      badge={preview && <StatusBadge tone="success" label={`Đã khóa · phiên bản ${preview.baseVersion.revision}`} />}
      trail={<>Kỳ sản lượng / {period || 'Đề nghị mở khóa'}</>} />
    <RequestState {...query} />
    {preview && <UnlockFormEditor key={preview.baseVersion.id} id={id} preview={preview} reload={query.retry}
      initialLines={params.getAll('line').filter(value => preview.lines.some(item => item.id === value))} />}
  </div>;
}

function UnlockFormEditor({ id, preview, reload, initialLines }: { id: string; preview: UnlockPreview; reload: () => void; initialLines: string[] }) {
  const navigate = useNavigate();
  const blank: UnlockForm = {
    baseVersionId: preview.baseVersion.id, lineIds: initialLines, fileNames: [], discrepancy: '', reason: '', basis: '', scope: '', impact: '',
  };
  const [value, setValue] = useState(blank);
  const [files, setFiles] = useState<File[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>();
  const [validated, setValidated] = useState(false);
  const availableLineIds = value.lineIds.filter(line => preview.lines.some(item => item.id === line));
  const impactQuery = useOutputRequest(() => availableLineIds.length
    ? outputsApi.unlockImpact(id, value.baseVersionId, availableLineIds)
    : Promise.resolve(undefined), `${value.baseVersionId}:${[...availableLineIds].sort().join(',')}`);
  const impact = impactQuery.result;
  const impactBusy = availableLineIds.length > 0 && impactQuery.pending;
  const [store] = useState(() => draftStore<UnlockForm>(draftKeys.unlockOutput(id), () => preview.baseVersion.revision));
  const draft = useFormDraft({
    store, value, dirty: value.lineIds.length > 0 || value.fileNames.length > 0 || fields.some(([field]) => Boolean(value[field])),
    onRestore: saved => { setValue(saved); setFiles([]); setValidated(false); },
    onReset: () => { setValue(blank); setFiles([]); setValidated(false); },
  });
  const details = error instanceof ApiError ? error.details as { requestId?: string; lineIds?: string[] } : undefined;
  const conflict = error instanceof ApiError && error.code === 'OUTPUT_UNLOCK_OVERLAP' ? details : undefined;
  const stale = error instanceof ApiError && ['OUTPUT_UNLOCK_STALE', 'OUTPUT_UNLOCK_PERIOD'].includes(error.code);

  const gaps: string[] = fields.filter(([field]) => (field !== 'impact' || impact) && !value[field].trim()).map(([field]) => field);
  if (!availableLineIds.length) gaps.push('lineIds');
  const missing = validated ? gaps : [];
  const update = (field: keyof UnlockFields, text: string) => setValue(current => ({ ...current, [field]: text }));
  const fieldError = (field: keyof UnlockFields, message: string) => missing.includes(field) ? message : undefined;

  async function submit(event: FormEvent) {
    event.preventDefault();
    setError(undefined);
    setValidated(true);
    if (gaps.length || !impact || impact.hasUnknownVersion) return;
    setBusy(true);
    try {
      await draft.flush();
      const result = await outputsApi.submitUnlock(id, { ...value, lineIds: availableLineIds, impactToken: impact.token }, files);
      draft.done();
      navigate(ROUTES.outputUnlock(result.request.id), { replace: true });
    } catch (failure) {
      setError(failure);
      if (failure instanceof ApiError && failure.code === 'OUTPUT_UNLOCK_IMPACT_CHANGED') impactQuery.retry();
    } finally { setBusy(false); }
  }

  const impactInput = <InputField label="Ảnh hưởng dự kiến" required aria-label="Ảnh hưởng dự kiến *" maxLength={1000}
    value={value.impact} error={fieldError('impact', 'Cần ghi nhận ảnh hưởng sau khi tra cứu.')} disabled={!impact || busy}
    className={impact?.payments.length ? 'out-s3-cell-field' : undefined} onChange={event => update('impact', event.target.value)} />;

  return <form className="out-s3-workspace" onSubmit={submit} noValidate>
    <DraftBanner draft={draft} disabled={busy} />
    {missing.length > 0 && <Alert tone="danger" title={`Kiểm tra lại ${missing.length} nội dung`}>
      Bổ sung {missing.map(field => field === 'lineIds' ? 'bản ghi cần sửa' : fields.find(([name]) => name === field)?.[1].toLowerCase()).join(', ')} trước khi trình.
    </Alert>}
    {conflict ? <Alert tone="warning" title="Có bản ghi thuộc đề nghị đang xử lý."
      action={conflict.requestId && <Link to={ROUTES.outputUnlock(conflict.requestId)}>Mở đề nghị đang xử lý</Link>}>
      Dòng trùng phạm vi: {preview.lines.filter(l => conflict.lineIds?.includes(l.id)).map(l => l.code).join(', ')}.
    </Alert> : <OutputActionError message={error ? outputError(error) : ''}>
      {stale && <button type="button" onClick={reload}>Tải lại kỳ</button>}
    </OutputActionError>}
    <S3Card title={`Phiên bản đã khóa v${preview.baseVersion.revision} · ${preview.lines.length} dòng sản lượng`}
      subtitle="Chọn các bản ghi cần sửa">
      {missing.includes('lineIds') && <div className="out-s3-card__body"><Alert tone="danger" title="Chọn ít nhất một bản ghi cần sửa." /></div>}
      <fieldset disabled={busy}>
        <UnlockLines lines={preview.lines} choices={{ selected: availableLineIds, toggle: line => {
          setValue(current => ({ ...current, lineIds: current.lineIds.includes(line) ? current.lineIds.filter(id => id !== line) : [...current.lineIds, line] }));
          setError(undefined);
        } }} />
      </fieldset>
    </S3Card>
    <S3Card title="Nội dung đề nghị" body>
      <fieldset disabled={busy}>
        <div className="out-s3-fields">
          <div className="out-s3-span"><TextAreaField label="Nội dung sai lệch" aria-label="Nội dung sai lệch *" required
            value={value.discrepancy} maxLength={1000} error={fieldError('discrepancy', 'Nhập nội dung sai lệch')}
            onChange={event => update('discrepancy', event.target.value)} /></div>
          <TextAreaField label="Lý do" aria-label="Lý do *" required value={value.reason} maxLength={1000}
            error={fieldError('reason', 'Nhập lý do')} onChange={event => update('reason', event.target.value)} />
          <TextAreaField label="Căn cứ" aria-label="Căn cứ điều chỉnh *" required value={value.basis} maxLength={1000}
            error={fieldError('basis', 'Nhập căn cứ')} onChange={event => update('basis', event.target.value)} />
          <InputField className="out-s3-span" label="Phạm vi dự kiến thay đổi" aria-label="Phạm vi dự kiến thay đổi *" required
            value={value.scope} maxLength={1000} error={fieldError('scope', 'Nhập phạm vi dự kiến thay đổi')}
            onChange={event => update('scope', event.target.value)} />
          <div className="out-s3-attachments out-s3-span">
            <div className="out-s3-attachment"><Icon name="file" size={20} /><div>
              {value.fileNames.length ? value.fileNames.map((name, i) => <div key={`${name}:${i}`}><strong>{name}</strong>
                <small>{files[i] ? `Chứng từ giải trình · ${Math.ceil(files[i].size / 1024)} KB` : 'Chứng từ lưu trong bản nháp'}</small>
              </div>) : <strong>Chứng từ giải trình</strong>}
            </div></div>
            <label className="btn btn--secondary out-s3-file">Đính kèm thêm
              <input aria-label="Chứng từ giải trình" type="file" multiple onChange={event => {
                const next = [...files, ...Array.from(event.target.files ?? [])];
                setFiles(next); setValue(current => ({ ...current, fileNames: next.map(file => file.name) }));
                event.target.value = '';
              }} />
            </label>
          </div>
        </div>
        {!files.length && value.fileNames.length > 0 && <Alert tone="warning" title="Chọn lại chứng từ từ bản nháp">{value.fileNames.join(', ')}</Alert>}
        {!value.basis.trim() && <small>Nếu chưa đủ căn cứ, lưu nháp và yêu cầu đơn vị phát hiện bổ sung bằng chứng trước khi trình.</small>}
      </fieldset>
    </S3Card>
    <S3Card title="Bảng thanh toán đã dùng dữ liệu kỳ"
      subtitle="Hệ thống xác định tự động · Trưởng phòng ghi nhận ảnh hưởng dự kiến">
      {impactBusy && <div className="out-s3-card__body"><p role="status">Đang tra cứu dữ liệu thanh toán…</p></div>}
      {impactQuery.error && <div className="out-s3-card__body"><Alert tone="danger" title="Chưa tra được dữ liệu tham chiếu thanh toán"
        action={<button type="button" aria-label="Thử lại tra cứu" onClick={impactQuery.retry}>Thử lại</button>}>
        Thử lại trước khi xác nhận ảnh hưởng.
      </Alert></div>}
      {impact && <>
        <PaymentReferences payments={impact.payments} lines={preview.lines} impact={impactInput} />
        {impact.hasUnknownVersion && <div className="out-s3-card__footer"><Alert tone="danger"
          title="Cần đối chiếu phiên bản tham chiếu của bảng thanh toán trước khi trình." /></div>}
        {impact.payments.some(p => ['Approved', 'Signing', 'Signed', 'Issued'].includes(p.status)) &&
          <div className="out-s3-card__footer"><Alert tone="warning" title="Có bảng đã duyệt hoặc ký">
            Ghi rõ ảnh hưởng dự kiến để Kế toán đối chiếu sau khi khóa lại.
          </Alert></div>}
      </>}
      {!availableLineIds.length && <div className="out-s3-card__body"><p>Chọn bản ghi để tra cứu dữ liệu thanh toán liên quan.</p></div>}
    </S3Card>
    <div className="out-s3-actions"><DraftNote draft={draft} />
      <ButtonLink variant="secondary" to={ROUTES.outputPeriod(id)}>Hủy</ButtonLink>
      <Button variant="secondary" type="button" disabled={busy} onClick={() => void draft.flush()}>Lưu nháp</Button>
      <Button type="submit" disabled={busy || impactBusy || impact?.hasUnknownVersion || Boolean(stale) || (!files.length && value.fileNames.length > 0)}>Trình Ban Giám đốc</Button>
    </div>
  </form>;
}
