import { useState } from 'react';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';

export type ReportFormat = 'xlsx' | 'pdf';

const FORMATS: { value: ReportFormat; label: string }[] = [
  { value: 'xlsx', label: 'Bảng tính (.xlsx)' },
  { value: 'pdf', label: 'Tài liệu in (.pdf)' },
];

type ReportExportDialogProps = {
  title: string;
  summary: string;
  onExport: (format: ReportFormat) => Promise<void>;
  onClose: () => void;
};

/** Chọn định dạng rồi xuất báo cáo; lỗi giữ hộp thoại mở để thử lại. */
export function ReportExportDialog({ title, summary, onExport, onClose }: ReportExportDialogProps) {
  const { user } = useAuth();
  const [format, setFormat] = useState<ReportFormat>('xlsx');
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState(false);

  async function submit() {
    setBusy(true);
    setFailed(false);
    try {
      await onExport(format);
      onClose();
    } catch {
      setFailed(true);
      setBusy(false);
    }
  }

  return (
    <Dialog
      title={title}
      description={summary}
      width={520}
      onClose={busy ? () => undefined : onClose}
      actions={
        <>
          <Button variant="secondary" disabled={busy} onClick={onClose}>Hủy</Button>
          <Button disabled={busy} onClick={submit}>{busy ? 'Đang xuất…' : 'Xuất báo cáo'}</Button>
        </>
      }
    >
      <fieldset className="report-formats">
        <legend>Định dạng</legend>
        {FORMATS.map((item) => (
          <label key={item.value}>
            <input type="radio" name="report-format" checked={format === item.value} disabled={busy} onChange={() => setFormat(item.value)} />
            {item.label}
          </label>
        ))}
      </fieldset>
      <p className="report-formats__note">Báo cáo ghi người xuất ({user?.fullName}) và thời điểm xuất.</p>
      {failed && (
        <Alert tone="danger" title="Xuất báo cáo thất bại">Chưa có tập tin nào được tạo. Vui lòng thử lại.</Alert>
      )}
    </Dialog>
  );
}
