import { useId, useState } from 'react';
import { Button } from '@/components/button/Button';
import { formatFileSize } from '@/components/file-upload/FileUploadField';
import { Icon } from '@/components/icon/Icon';
import { outputsApi } from '../api/outputsApi';
import type { Evidence } from '../types/output';
import { outputError } from '../utils/outputErrors';
import { outputDate } from '../utils/outputFormat';
import { Notice } from './OutputLayout';

const fileTypes = '.pdf,.doc,.docx,.xls,.xlsx,.jpg,.jpeg,.png';

export function EvidenceInput({ label, file, change }: { label: string; file?: File | null; change: (file?: File) => void }) {
  const id = useId();
  return <div className="out-upload">
    {file && <div className="out-evidence">
      <Icon name="file" /><div><strong>{file.name}</strong><small>{formatFileSize(file.size)}</small></div>
    </div>}
    <div className="out-file-control">
      <input id={id} className="visually-hidden" type="file" accept={fileTypes} required onChange={event => change(event.target.files?.[0])} />
      <label htmlFor={id} className="btn btn--secondary">{label}</label>
    </div>
  </div>;
}

export function EvidenceList({ line, files }: { line: string; files: Evidence[] }) {
  const [error, setError] = useState('');
  return <>
    {error && <Notice tone="danger">{error}</Notice>}
    {files.length === 0 && <p className="out-muted">Chưa có chứng từ.</p>}
    {files.map(file => <div key={file.id} className="out-evidence">
      <Icon name="file" /><div><strong>{file.name}</strong><small>{outputDate(file.uploadedAt)} · {Math.ceil(file.size / 1024)} KB</small></div>
      <Button variant="ghost" onClick={() => {
        setError('');
        outputsApi.download(line, file).catch(failure => setError(outputError(failure)));
      }}>Tải xuống</Button>
    </div>)}
  </>;
}
