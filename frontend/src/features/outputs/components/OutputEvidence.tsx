import { useEffect, useId, useState } from 'react';
import { Button } from '@/components/button/Button';
import { formatFileSize } from '@/components/file-upload/FileUploadField';
import { Icon } from '@/components/icon/Icon';
import { Dialog } from '@/components/feedback/Dialog';
import { outputsApi } from '../api/outputsApi';
import type { Evidence } from '../types/output';
import { outputError } from '../utils/outputErrors';
import { outputDate } from '../utils/outputFormat';
import { Notice } from './OutputLayout';

const fileTypes = '.pdf,.doc,.docx,.xls,.xlsx,.jpg,.jpeg,.png';

/** missingName: tệp đã chọn trước khi khôi phục bản nháp; bản nháp chỉ giữ tên nên phải chọn lại. */
export function EvidenceInput({ label, file, change, missingName }: {
  label: string; file?: File | null; change: (file?: File) => void; missingName?: string;
}) {
  const id = useId();
  const [preview, setPreview] = useState(false);
  return <><div className="out-upload">
    {file && <div className="out-evidence">
      <Icon name="file" /><div><strong>{file.name}</strong><small>{formatFileSize(file.size)}</small></div><Button variant="ghost" onClick={() => setPreview(true)}>Xem</Button>
    </div>}
    {!file && missingName && <small role="status">Cần chọn lại tệp: {missingName}</small>}
    <div className="out-file-control">
      <input id={id} className="visually-hidden" type="file" accept={fileTypes} required onChange={event => change(event.target.files?.[0])} />
      <label htmlFor={id} className="btn btn--secondary">{label}</label>
    </div>
  </div>{preview && file && <EvidencePreview blob={file} name={file.name} close={() => setPreview(false)} />}</>;
}

export function EvidenceList({ line, files }: { line: string; files: Evidence[] }) {
  const [error, setError] = useState('');
  const [pending, setPending] = useState('');
  const [preview, setPreview] = useState<{ blob: Blob; name: string }>();
  return <>
    {error && <Notice tone="danger">{error}</Notice>}
    {files.length === 0 && <p className="out-muted">Chưa có chứng từ.</p>}
    {files.map(file => <div key={file.id} className="out-evidence">
      <Icon name="file" /><div><strong>{file.name}</strong><small>{outputDate(file.uploadedAt)} · {Math.ceil(file.size / 1024)} KB</small></div>
      <Button variant="ghost" disabled={pending === file.id} onClick={async () => {
        setError(''); setPending(file.id);
        try { setPreview({ blob: await outputsApi.preview(line, file), name: file.name }); }
        catch (failure) { setError(outputError(failure)); }
        finally { setPending(''); }
      }}>{pending === file.id ? 'Đang mở…' : 'Xem'}</Button>
      <Button variant="ghost" onClick={() => {
        setError('');
        outputsApi.download(line, file).catch(failure => setError(outputError(failure)));
      }}>Tải xuống</Button>
    </div>)}
    {preview && <EvidencePreview {...preview} close={() => setPreview(undefined)} />}
  </>;
}

function EvidencePreview({ blob, name, close }: { blob: Blob; name: string; close: () => void }) {
  const [url, setUrl] = useState('');
  const extension = name.split('.').at(-1)?.toLowerCase();
  const type = extension === 'pdf' ? 'application/pdf' : extension === 'png' ? 'image/png' : ['jpg', 'jpeg'].includes(extension ?? '') ? 'image/jpeg' : '';
  useEffect(() => {
    const objectUrl = URL.createObjectURL(type ? new Blob([blob], { type }) : blob);
    setUrl(objectUrl);
    return () => URL.revokeObjectURL(objectUrl);
  }, [blob, type]);
  return <Dialog title={name} width={960} onClose={close} actions={<><Button variant="secondary" onClick={close}>Đóng</Button>{url && <a className="btn btn--primary" href={url} download={name}>Tải xuống</a>}</>}>
    {url && type === 'application/pdf' ? <iframe className="out-document-preview" title={`Xem ${name}`} src={url} />
      : url && type.startsWith('image/') ? <img className="out-image-preview" alt={name} src={url} />
        : <p>Định dạng này được mở bằng ứng dụng trên máy. Tải chứng từ để xem đầy đủ.</p>}
  </Dialog>;
}
