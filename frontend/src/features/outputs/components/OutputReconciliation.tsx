import { useState } from 'react';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { InputField } from '@/components/form/InputField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { outputsApi } from '../api/outputsApi';
import { useOutputRequest } from '../hooks/useOutputRequest';
import type { OutputLine } from '../types/output';
import { outputError } from '../utils/outputErrors';
import { RequestState } from './OutputLayout';
import { S3Card } from './OutputUnlockParts';

export function OutputReconciliation({ line, canOpen, canClose }: { line: OutputLine; canOpen: boolean; canClose: boolean }) {
  const query = useOutputRequest(() => outputsApi.hold(line.id), line.id);
  const [editing, setEditing] = useState(false);
  const [reason, setReason] = useState('');
  const [basis, setBasis] = useState('');
  const [evidence, setEvidence] = useState('');
  const [adjusted, setAdjusted] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const hold = query.result;

  async function save() {
    setBusy(true); setError('');
    try {
      if (hold) await outputsApi.finishHold(line.id, { conclusion: reason, basis, adjusted });
      else await outputsApi.startHold(line.id, { reason, reportedBy: basis, evidenceId: evidence || undefined });
      setEditing(false); setReason(''); setBasis(''); setEvidence(''); setAdjusted(false); query.retry();
    } catch (failure) { setError(outputError(failure)); }
    finally { setBusy(false); }
  }

  return <div className="out-s3"><S3Card title="Đối soát sai lệch" body>
    <RequestState {...query} />
    {error && <Alert tone="danger" title={error} />}
    {hold && <Alert tone="warning" title={`Đang đối soát v${hold.openedVersion}`}>{hold.reportedBy} · {hold.reason}</Alert>}
    {!query.pending && !query.error && !editing && ((hold && canClose) || (!hold && canOpen && line.status === 'Confirmed')) &&
      <div><Button variant="secondary" onClick={() => setEditing(true)}>{hold ? 'Kết thúc đối soát' : 'Mở yêu cầu đối soát'}</Button></div>}
    {editing && <div className="out-stack">
      <TextAreaField label={hold ? 'Kết luận' : 'Lý do'} maxLength={1000} value={reason}
        onChange={event => setReason(event.target.value)} />
      <InputField label={hold ? 'Căn cứ' : 'Người hoặc đơn vị báo sai lệch'} maxLength={1000} value={basis}
        onChange={event => setBasis(event.target.value)} />
      {hold ? <label className="out-s3-working-choice"><input className="out-s3-choice" type="checkbox" checked={adjusted}
        onChange={event => setAdjusted(event.target.checked)} /> Kết luận dựa trên bản ghi đã điều chỉnh</label>
        : <label className="out-dialog-field">Chứng từ đã có (tùy chọn)
          <select value={evidence} onChange={event => setEvidence(event.target.value)}>
            <option value="">Chọn chứng từ</option>{line.files.map(file => <option key={file.id} value={file.id}>{file.name}</option>)}
          </select>
        </label>}
      <div className="out-s3-actions">
        <Button variant="secondary" disabled={busy} onClick={() => setEditing(false)}>Hủy</Button>
        <Button disabled={busy || !reason.trim() || !basis.trim()} onClick={save}>Lưu</Button>
      </div>
    </div>}
  </S3Card></div>;
}
