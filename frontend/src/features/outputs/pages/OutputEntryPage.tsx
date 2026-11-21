import { useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { Button, ButtonLink } from '@/components/button/Button';
import { ROUTES } from '@/constants/routes';
import { outputsApi } from '../api/outputsApi';
import { EntryTabs } from '../components/OutputEntryTabs';
import { EvidenceInput } from '../components/OutputEvidence';
import { ChoiceField, LineFields } from '../components/OutputFormFields';
import { Notice, OutputHeader, Panel, RequestState } from '../components/OutputLayout';
import { useOutputRequest } from '../hooks/useOutputRequest';
import { outputError, outputMessage } from '../utils/outputErrors';
import { toDraft, type OutputFields } from '../utils/outputForm';

type DraftRow = OutputFields & { id: string; sourceKey: string; file: File | null };
type Check = Awaited<ReturnType<typeof outputsApi.check>>;
const emptyRow = (): DraftRow => ({ id: crypto.randomUUID(), serviceId: '', areaId: '', unit: '', quantity: '', performedAt: '', sourceKey: '', file: null });

export function OutputEntryPage() {
  const options = useOutputRequest(outputsApi.options);
  const navigate = useNavigate();
  const [customer, setCustomer] = useState('');
  const [contract, setContract] = useState('');
  const [period, setPeriod] = useState('');
  const [rows, setRows] = useState(() => [emptyRow()]);
  const [check, setCheck] = useState<Check>();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const contracts = options.result?.contracts ?? [];
  const customers = [...new Map(contracts.map(x => [x.customerId, { id: x.customerId, label: x.customer }])).values()];
  const lines = () => rows.map(row => ({ ...toDraft(row), file: row.file, sourceKey: row.sourceKey }));
  const exceptions = check?.lines.some(line => line.exception);
  const failed = check?.lines.some(line => line.error);
  const setRow = (id: string, patch: Partial<DraftRow>) => {
    setRows(current => current.map(row => row.id === id ? { ...row, ...patch } : row));
    setCheck(undefined);
  };
  async function run(event: FormEvent) {
    event.preventDefault();
    setBusy(true); setError(''); setCheck(undefined);
    try { setCheck(await outputsApi.check(contract, period, lines())); }
    catch (failure) { setError(outputError(failure)); }
    finally { setBusy(false); }
  }
  async function save() {
    setBusy(true); setError('');
    try {
      const result = await outputsApi.create(contract, period, lines(), Boolean(exceptions));
      navigate(result.items.length === 1 ? ROUTES.outputDetail(result.items[0].id) : ROUTES.outputs);
    } catch (failure) { setError(outputError(failure)); }
    finally { setBusy(false); }
  }
  return <div className="out-page">
    <OutputHeader title="Ghi nhận sản lượng" trail="Ghi nhận sản lượng"
      subtitle="Ghi nhận dịch vụ thực tế vào kỳ của hợp đồng từ chứng từ vận hành hoặc dữ liệu khu vực."
      actions={<><ButtonLink to={ROUTES.outputs} variant="secondary">Hủy</ButtonLink>
        <Button type="submit" form="output-entry" disabled={busy || options.pending}>Kiểm tra dữ liệu</Button></>} />
    <EntryTabs sources={false} />
    <RequestState {...options} />
    {error && <Notice tone="danger">{error}</Notice>}
    <form id="output-entry" className="out-stack" onSubmit={run}>
      <fieldset disabled={busy}>
        <Panel title="Khách hàng, hợp đồng và kỳ"><div className="out-grid out-grid--three">
          <ChoiceField required label="Khách hàng" choices={customers} value={customer} onChange={id => { setCustomer(id); setContract(''); setCheck(undefined); }} />
          <ChoiceField required label="Hợp đồng" choices={contracts.filter(x => x.customerId === customer).map(x => ({ id: x.id, label: x.code }))}
            value={contract} onChange={id => { setContract(id); setCheck(undefined); }} />
          <label>Kỳ ghi nhận *<input type="month" value={period} required onChange={e => { setPeriod(e.target.value); setCheck(undefined); }} /></label>
        </div></Panel>
        {rows.map((row, index) => <Panel key={row.id} title={`Dòng ${String(index + 1).padStart(2, '0')}`}>
          <LineFields fields={row} change={patch => setRow(row.id, patch)} options={options.result} />
          <div className="out-grid out-grid--three out-evidence-fields">
            <label>Mã dòng chứng từ *<input required maxLength={120} value={row.sourceKey} onChange={e => setRow(row.id, { sourceKey: e.target.value })} /></label>
            <EvidenceInput label="Đính kèm chứng từ *" file={row.file} change={file => setRow(row.id, { file: file ?? null })} />
            {rows.length > 1 && <Button variant="ghost" onClick={() => { setRows(current => current.filter(x => x.id !== row.id)); setCheck(undefined); }}>Xóa dòng</Button>}
          </div>
        </Panel>)}
        <Button variant="secondary" disabled={rows.length >= 20} onClick={() => { setRows(current => [...current, emptyRow()]); setCheck(undefined); }}>+ Thêm dòng</Button>
      </fieldset>
    </form>
    {check && <Panel title="Rà soát trước khi xác nhận">
      {check.lines.some(line => line.missingPrice) && <Notice tone="warning">Thiếu bảng giá Effective ở một số dòng. Bạn vẫn có thể ghi nhận các dòng hợp lệ.</Notice>}
      <ul className="out-checklist">{check.lines.map(line => <li key={line.index}><strong>Dòng {line.index + 1}</strong> · {line.error || line.exception
        ? outputMessage(line.error ?? line.exception!) : 'Đủ điều kiện ghi nhận'}</li>)}</ul>
      <div className="out-actions out-actions--right"><Button disabled={busy || failed} onClick={save}>{exceptions ? 'Ghi nhận và lưu ngoại lệ' : 'Xác nhận ghi nhận'}</Button></div>
    </Panel>}
  </div>;
}
