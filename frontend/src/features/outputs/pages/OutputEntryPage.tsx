import { useEffect, useRef, useState, type FormEvent } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { DateInput } from '@/components/form/DateInput';
import { Button, ButtonLink } from '@/components/button/Button';
import { DraftBanner, DraftNote } from '@/components/draft/DraftStatus';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { useFormDraft } from '@/hooks/useFormDraft';
import { draftKeys, draftStore } from '@/lib/drafts/draftStore';
import { outputsApi } from '../api/outputsApi';
import { EntryTabs } from '../components/OutputEntryTabs';
import { EvidenceInput } from '../components/OutputEvidence';
import { DependentLineFields } from '../components/OutputFormFields';
import { SearchableChoiceField } from '../components/SearchableChoiceField';
import { Notice, OutputHeader, Panel, RequestState } from '../components/OutputLayout';
import { useOutputRequest } from '../hooks/useOutputRequest';
import { outputError, outputMessage } from '../utils/outputErrors';
import { toDraft, type OutputFields } from '../utils/outputForm';

type DraftRow = OutputFields & { id: string; sourceKey: string; file: File | null; fileName?: string; ready: boolean };
/** Những gì đang nhập, giữ làm bản nháp; tệp chỉ giữ tên. */
type EntryDraft = { customer: string; contract: string; period: string; rows: Omit<DraftRow, 'file' | 'ready'>[] };
const rowFields = ['serviceId', 'areaId', 'unit', 'quantity', 'performedAt', 'sourceKey', 'fileName'] as const;
type Check = Awaited<ReturnType<typeof outputsApi.check>>;
const emptyRow = (): DraftRow => ({ id: crypto.randomUUID(), serviceId: '', areaId: '', unit: '', quantity: '', performedAt: '', sourceKey: '', file: null, ready: false });

export function OutputEntryPage() {
  const options = useOutputRequest(signal => outputsApi.inputOptions('', '', '', signal));
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const target = params.get('contract') ?? '';
  const appliedTarget = useRef('');
  const [customer, setCustomer] = useState('');
  const [contract, setContract] = useState('');
  const [period, setPeriod] = useState('');
  const [rows, setRows] = useState(() => [emptyRow()]);
  const [check, setCheck] = useState<Check>();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [formStore] = useState(() => draftStore<EntryDraft>(draftKeys.newOutput));
  const draft = useFormDraft({
    store: formStore,
    value: { customer, contract, period, rows: rows.map(({ file: _, ready: __, ...row }) => row) },
    dirty: (!target && !!(customer || contract)) || !!period || rows.length > 1 || rows.some(row => rowFields.some(key => !!row[key])),
    enabled: !busy,
    onRestore: saved => {
      appliedTarget.current = target;
      setCustomer(saved.customer); setContract(saved.contract); setPeriod(saved.period);
      setRows(saved.rows.map(row => ({ ...row, file: null, ready: false })));
      setCheck(undefined);
    },
    onReset: () => { setCustomer(''); setContract(''); setPeriod(''); setRows([emptyRow()]); setCheck(undefined); setError(''); },
  });
  const contracts = options.result?.contracts ?? [];
  useEffect(() => {
    if (!target || appliedTarget.current === target || !options.result) return;
    appliedTarget.current = target;
    const selected = options.result.contracts.find(item => item.code === target);
    if (selected) {
      setCustomer(selected.customerId);
      setContract(selected.id);
    } else setError('Hợp đồng này chưa thể ghi nhận sản lượng.');
  }, [options.result, target]);
  const customers = [...new Map(contracts.map(x => [x.customerId, { id: x.customerId, label: x.customer }])).values()];
  const lines = () => rows.map(row => ({ ...toDraft(row), file: row.file, sourceKey: row.sourceKey }));
  const failed = check?.lines.some(line => line.error);
  const ready = !!period && rows.every(row => row.ready && row.performedAt.slice(0, 7) === period);
  const setRow = (id: string, patch: Partial<DraftRow>) => {
    setRows(current => current.map(row => row.id === id ? { ...row, ...patch,
      ...(('performedAt' in patch || 'serviceId' in patch || 'areaId' in patch) ? { ready: false } : {}) } : row));
    setCheck(undefined);
  };
  function changeContract(id: string) {
    setContract(id);
    const selected = contracts.find(item => item.id === id);
    if (selected) setCustomer(selected.customerId);
    setRows(current => current.map(row => ({ ...row, ready: false })));
    setCheck(undefined);
  }
  function markReady(id: string, value: boolean) {
    setRows(current => current.some(row => row.id === id && row.ready !== value)
      ? current.map(row => row.id === id ? { ...row, ready: value } : row) : current);
  }
  async function run(event: FormEvent) {
    event.preventDefault();
    if (!ready) return;
    setBusy(true); setError(''); setCheck(undefined);
    try { setCheck(await outputsApi.check(contract, period, lines())); }
    catch (failure) { setError(outputError(failure)); }
    finally { setBusy(false); }
  }
  async function save() {
    await draft.flush();
    setBusy(true); setError('');
    try {
      const result = await outputsApi.create(contract, period, lines());
      draft.done();
      navigate(result.items.length === 1 ? ROUTES.outputDetail(result.items[0].id) : ROUTES.outputs);
    } catch (failure) { setError(outputError(failure)); }
    finally { setBusy(false); }
  }
  return <div className="out-page out-page--entry">
    <OutputHeader title="Ghi nhận sản lượng" trail="Ghi nhận sản lượng"
      actions={<><DraftNote draft={draft} /><ButtonLink to={ROUTES.outputs} variant="secondary">Hủy</ButtonLink>
        <Button type="submit" form="output-entry" disabled={busy || options.pending || !ready}>Kiểm tra dữ liệu</Button></>} />
    <DraftBanner draft={draft} disabled={busy} />
    <EntryTabs sources={false} />
    <RequestState {...options} />
    {error && <Notice tone="danger">{error}</Notice>}
    <form id="output-entry" className="out-stack" onSubmit={run}>
      <fieldset disabled={busy}>
        <Panel title={<span className="out-panel-title">Khách hàng, hợp đồng và kỳ {contracts.find(x => x.id === contract)?.signedAt && <StatusBadge label="Đã ký đủ hai bên" tone="success" />}</span>}><div className="out-grid out-grid--three">
          <SearchableChoiceField label="Khách hàng" placeholder="Tìm tên khách hàng" choices={customers}
            value={customer} disabled={options.pending} onChange={id => { setCustomer(id); changeContract(''); }} />
          <SearchableChoiceField label="Hợp đồng" placeholder="Tìm mã HĐ hoặc tên khách hàng"
            choices={contracts.filter(x => !customer || x.customerId === customer).map(x => ({ id: x.id, label: x.code, detail: x.customer }))}
            disabled={options.pending} value={contract} onChange={changeContract} />
          <label><span>Kỳ ghi nhận<span className="field__required"> *</span></span><DateInput type="month" value={period} required min="1900-01" max="9998-12" onChange={e => { setPeriod(e.target.value); setCheck(undefined); }} /><small>Thời điểm phát sinh của mỗi dòng phải thuộc kỳ này.</small></label>
        </div><p className="out-muted">Đổi khách hàng hoặc hợp đồng sẽ kiểm tra lại dịch vụ và khu vực của từng dòng.</p></Panel>
        {rows.map((row, index) => <Panel key={row.id} title={<span className="out-panel-title">{`Dòng ${String(index + 1).padStart(2, '0')}`}
          <Button variant="ghost" disabled={rows.length === 1} onClick={() => { setRows(current => current.filter(x => x.id !== row.id)); setCheck(undefined); }} aria-label={`Xóa dòng ${index + 1}`}>Xóa</Button></span>}>
          <DependentLineFields contractId={contract} fields={row} change={patch => setRow(row.id, patch)} onReady={value => markReady(row.id, value)} />
          {period && row.performedAt && row.performedAt.slice(0, 7) !== period && <Notice tone="warning">Thời điểm phát sinh phải thuộc kỳ ghi nhận đã chọn.</Notice>}
          <div className="out-entry-evidence out-evidence-fields">
            <label><span>Mã dòng chứng từ<span className="field__required"> *</span></span><input required maxLength={120} value={row.sourceKey} onChange={e => setRow(row.id, { sourceKey: e.target.value })} /></label>
            <EvidenceInput label="Đính kèm chứng từ *" file={row.file} missingName={row.fileName}
              change={file => setRow(row.id, { file: file ?? null, fileName: file?.name })} />
          </div>
        </Panel>)}
        <Button variant="secondary" disabled={rows.length >= 20} onClick={() => { setRows(current => [...current, emptyRow()]); setCheck(undefined); }}>+ Thêm dòng</Button>
      </fieldset>
    </form>
    {check && <Panel title="Rà soát trước khi xác nhận">
      {check.lines.some(line => line.missingPrice) && <Notice tone="warning">Thiếu bảng giá Effective ở một số dòng. Bạn vẫn có thể ghi nhận các dòng hợp lệ.</Notice>}
      <ul className="out-checklist">{check.lines.map(line => <li key={line.index}><strong>Dòng {line.index + 1}</strong> · {line.error
        ? outputMessage(line.error) : 'Đủ điều kiện ghi nhận'}</li>)}</ul>
      <div className="out-actions out-actions--right"><Button disabled={busy || failed || !ready} onClick={save}>Xác nhận ghi nhận</Button></div>
    </Panel>}
  </div>;
}
