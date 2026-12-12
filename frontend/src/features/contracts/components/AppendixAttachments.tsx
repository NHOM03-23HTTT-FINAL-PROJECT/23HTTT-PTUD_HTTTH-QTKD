import { useEffect, useRef, useState } from 'react';
import { Icon } from '@/components/icon/Icon';
import { appendicesApi } from '../api/appendicesApi';
import type { AppendixDetail } from '../types/appendix';
import { documentErrorMessage } from '../utils/documentPresentation';
import { FileUploadField, formatFileSize, type UploadedFile } from './ContractFileUpload';

export function AppendixAttachments({ appendix, editable, disabled = false, onChange, onBusyChange }: {
  appendix: AppendixDetail; editable: boolean; disabled?: boolean; onChange: (next: AppendixDetail) => void; onBusyChange?: (busy: boolean) => void;
}) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const locked = useRef(false);
  const keys = useRef(new Map<string, string>());
  const target = useRef(appendix.code);
  target.current = appendix.code;
  const mounted = useRef(true);
  useEffect(() => { mounted.current = true; return () => { mounted.current = false; }; }, []);

  function key(payload: string) {
    let value = keys.current.get(payload);
    if (!value) { value = crypto.randomUUID(); keys.current.set(payload, value); }
    return value;
  }
  async function change(files: UploadedFile[]) {
    if (locked.current || disabled || !editable) return;
    const added = files.find(file => file.file);
    const removed = appendix.attachments.find(file => !files.some(next => next.id === file.id));
    if (!added?.file && !removed) return;
    locked.current = true; setBusy(true); onBusyChange?.(true); setError('');
    const code = appendix.code;
    try {
      let result;
      if (added?.file) {
        const bytes = await added.file.arrayBuffer();
        const digest = Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256', bytes)), value => value.toString(16).padStart(2, '0')).join('');
        const payload = JSON.stringify(['upload', code, appendix.version, added.name, digest]);
        result = await appendicesApi.upload(code, appendix.version, added.file, key(payload));
      } else {
        const payload = JSON.stringify(['remove', code, appendix.version, removed!.id]);
        result = await appendicesApi.removeFile(code, removed!.id, appendix.version, key(payload));
      }
      if (mounted.current && target.current === code) onChange(result.appendix);
    } catch (cause) {
      if (mounted.current && target.current === code) setError(documentErrorMessage(cause));
    } finally {
      locked.current = false;
      if (mounted.current && target.current === code) { setBusy(false); onBusyChange?.(false); }
    }
  }
  async function download(file: UploadedFile) {
    try { await appendicesApi.download(appendix.code, file.id!, file.name); }
    catch (cause) { if (mounted.current) setError(documentErrorMessage(cause)); }
  }
  return <section className="side-card">
    {editable ? <FileUploadField headerTitle={`Tệp đính kèm (${appendix.attachments.length})`} label="Tệp phụ lục" files={appendix.attachments} multiple={false}
      disabled={disabled || busy} buttonLabel={busy ? 'Đang tải…' : 'Thêm tệp'}
      onChange={files => void change(files)} onDownload={download} error={error} /> : <>
      <h2 className="side-card__title">Tệp đính kèm ({appendix.attachments.length})</h2>
      {appendix.attachments.length ? <ul className="file-list">{appendix.attachments.map(file => <li className="file-list__item" key={file.id}>
        <Icon name="file" className="file-list__icon" />
        <button type="button" className="file-list__name" title={file.name} onClick={() => { setError(''); void download(file); }}>{file.name}</button>
        <span className="file-list__size">{formatFileSize(file.size)}</span>
      </li>)}</ul> : <p className="side-card__subtitle">Chưa có tệp đính kèm.</p>}
      {error && <p role="alert" className="field__error">{error}</p>}
    </>}
  </section>;
}
