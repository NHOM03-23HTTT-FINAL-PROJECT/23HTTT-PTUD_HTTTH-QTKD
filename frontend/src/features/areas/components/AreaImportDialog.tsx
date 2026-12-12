import { useRef, useState } from 'react';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { formatDateTime } from '@/utils/format';
import { areaImportApi, type AreaImportCheck, type AreaImportResult } from '../api/areaImportApi';

const MAX_SIZE = 5 * 1024 * 1024;
const INTRO = 'Tối đa 500 dòng, tập tin .xlsx không quá 5 MB. Các dòng lỗi được báo rõ và không chặn dòng hợp lệ.';

type Problem = { title: string; message: string; inline?: string };

function fileSize(bytes: number) {
  return bytes < 1024 * 1024 ? `${Math.max(1, Math.round(bytes / 1024))} KB` : `${(bytes / 1024 / 1024).toFixed(1)} MB`;
}

/** Lỗi đọc tập tin hoặc cấu trúc biểu mẫu, hiển thị ngay dưới vùng chọn tập tin. */
function fileProblem(error: unknown): Problem {
  if (error instanceof ApiError && error.status === 403)
    return { title: 'Bạn không có quyền tạo khu vực', message: 'Chỉ Trưởng phòng Khai thác được nhập danh mục khu vực.' };
  if (error instanceof ApiError && error.code === 'IMPORT_UNREADABLE')
    return { title: 'Không đọc được tập tin', message: 'Tập tin bị hỏng hoặc được bảo vệ bằng mật khẩu. Lưu lại tập tin không đặt mật khẩu rồi chọn lại.', inline: 'Không đọc được tập tin' };
  if (error instanceof ApiError && error.code === 'IMPORT_INVALID_FILE') {
    const missing = (error.details.missingHeaders as string[] | undefined) ?? [];
    const message = String(error.details.message ?? 'Tập tin không đúng biểu mẫu.');
    return {
      title: 'Tập tin không đúng biểu mẫu',
      message: missing.length > 0
        ? `Thiếu tiêu đề cột ${missing.map((h) => `"${h}"`).join(' và ')}. Tải biểu mẫu mới nhất và nhập lại.`
        : message,
      inline: missing.length > 0 ? `Thiếu cột ${missing.map((h) => `"${h}"`).join(', ')} ở trang Khu vực` : message,
    };
  }
  return { title: 'Không kiểm tra được tập tin', message: 'Đã xảy ra lỗi khi gửi tập tin. Vui lòng thử lại.' };
}

type AreaImportDialogProps = {
  onClose: () => void;
  onImported: (result: AreaImportResult, checked: AreaImportCheck) => void;
};

export function AreaImportDialog({ onClose, onImported }: AreaImportDialogProps) {
  const input = useRef<HTMLInputElement>(null);
  const [file, setFile] = useState<File | null>(null);
  const [check, setCheck] = useState<AreaImportCheck | null>(null);
  const [problem, setProblem] = useState<Problem | null>(null);
  const [saveError, setSaveError] = useState<Problem | null>(null);
  const [busy, setBusy] = useState<'check' | 'import' | 'report' | 'template' | null>(null);

  function choose(next: File | undefined) {
    if (!next) return;
    setFile(next);
    setCheck(null);
    setSaveError(null);
    setProblem(
      !next.name.toLowerCase().endsWith('.xlsx')
        ? { title: 'Tập tin không đúng biểu mẫu', message: 'Chỉ nhận tập tin .xlsx. Tải biểu mẫu và nhập lại.', inline: 'Tập tin phải có định dạng .xlsx' }
        : next.size > MAX_SIZE
          ? { title: 'Tập tin quá lớn', message: 'Tập tin vượt quá 5 MB. Tách thành nhiều tập tin rồi nhập lần lượt.', inline: 'Vượt quá 5 MB' }
          : null,
    );
  }

  function chooseAnother() {
    setCheck(null);
    setFile(null);
    setProblem(null);
    setSaveError(null);
    if (input.current) input.current.value = '';
    input.current?.click();
  }

  async function run(kind: NonNullable<typeof busy>, task: () => Promise<void>) {
    setBusy(kind);
    try { await task(); } finally { setBusy(null); }
  }

  const verify = () => run('check', async () => {
    try {
      setCheck(await areaImportApi.check(file!));
    } catch (error) {
      setProblem(fileProblem(error));
    }
  });

  const commit = () => run('import', async () => {
    setSaveError(null);
    try {
      onImported(await areaImportApi.commit(file!), check!);
    } catch (error) {
      if (error instanceof ApiError && error.code === 'IMPORT_NO_VALID_ROWS') {
        const rows = (error.details.rows as AreaImportCheck['rows'] | undefined) ?? check!.rows;
        setCheck({ ...check!, rows, validCount: 0, errorCount: rows.length });
        setSaveError({ title: 'Không còn dòng hợp lệ để nhập', message: 'Dữ liệu đã thay đổi từ lúc kiểm tra. Xem nguyên nhân ở từng dòng, sửa tập tin và kiểm tra lại.' });
      } else if (error instanceof ApiError && error.status === 403) {
        setSaveError(fileProblem(error));
      } else {
        setSaveError({ title: 'Không lưu được lượt nhập', message: 'Chưa có khu vực nào được tạo. Vui lòng thử lại.' });
      }
    }
  });

  const failure = (title: string) => (error: unknown) =>
    setSaveError({ title, message: error instanceof ApiError && error.status === 403 ? 'Bạn không có quyền tạo khu vực.' : 'Vui lòng thử lại.' });

  const picker = (
    <input
      ref={input}
      type="file"
      accept=".xlsx,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
      hidden
      onChange={(e) => choose(e.target.files?.[0])}
    />
  );

  if (check) {
    return (
      <Dialog
        title="Nhập danh mục khu vực từ tập tin"
        description={INTRO}
        width={960}
        className="area-import"
        onClose={busy === 'import' ? () => undefined : onClose}
        actions={
          <>
            {check.errorCount > 0 && (
              <button type="button" className="area-import__report" disabled={busy !== null}
                onClick={() => run('report', () => areaImportApi.checkReport(file!).catch(failure('Không tải được báo cáo lỗi')))}>
                Tải báo cáo lỗi
              </button>
            )}
            <Button variant="secondary" disabled={busy !== null} onClick={chooseAnother}>Chọn tập tin khác</Button>
            <Button disabled={busy !== null || check.validCount === 0} onClick={commit}>
              {busy === 'import' ? 'Đang nhập…' : 'Nhập các dòng hợp lệ'}
            </Button>
          </>
        }
      >
        {picker}
        <div className="area-import__stats">
          <div><span>Tổng số dòng</span><strong>{check.total}</strong></div>
          <div className="area-import__stat--valid"><span>Hợp lệ</span><strong>{check.validCount}</strong></div>
          <div className="area-import__stat--error"><span>Lỗi</span><strong>{check.errorCount}</strong></div>
        </div>
        {saveError && <Alert tone="danger" title={saveError.title}>{saveError.message}</Alert>}
        <div className="area-import__table">
          <table className="lookup-table lookup-table--static">
            <thead>
              <tr>
                <th scope="col">Dòng</th>
                <th scope="col">Mã khu vực</th>
                <th scope="col">Tên khu vực</th>
                <th scope="col">Khu vực cha</th>
                <th scope="col">Cấp</th>
                <th scope="col">Kết quả</th>
              </tr>
            </thead>
            <tbody>
              {check.rows.map((row) => (
                <tr key={row.row} className={row.valid ? undefined : 'area-import__row--error'}>
                  <td>{row.row}</td>
                  <td>{row.code || '—'}</td>
                  <td>{row.name || '—'}</td>
                  <td>{row.parentCode ?? '—'}</td>
                  <td>{row.level ?? '—'}</td>
                  <td>
                    {row.valid ? (
                      <StatusBadge label="Hợp lệ" tone="success" />
                    ) : (
                      <span className="lookup-table__stack">
                        <strong className="area-import__error">Lỗi</strong>
                        <small>{row.note}</small>
                      </span>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Dialog>
    );
  }

  return (
    <Dialog
      title="Nhập danh mục khu vực từ tập tin"
      description={INTRO}
      width={640}
      className="area-import"
      onClose={busy === 'check' ? () => undefined : onClose}
      actions={
        <>
          <Button variant="secondary" disabled={busy === 'check'} onClick={onClose}>Hủy</Button>
          <Button disabled={!file || busy !== null} onClick={verify}>
            {busy === 'check' ? 'Đang kiểm tra…' : 'Kiểm tra dữ liệu'}
          </Button>
        </>
      }
    >
      {picker}
      <div className="area-import__template">
        <div>
          <strong>Biểu mẫu nhập khu vực (.xlsx)</strong>
          <small>Trang Khu vực · Hướng dẫn · Loại mặt bằng. Cột bắt buộc có dấu *</small>
        </div>
        <Button variant="secondary" disabled={busy !== null}
          onClick={() => run('template', () => areaImportApi.template().catch(failure('Không tải được biểu mẫu')))}>
          Tải biểu mẫu
        </Button>
      </div>
      <button
        type="button"
        className={problem?.inline ? 'area-import__drop area-import__drop--error' : 'area-import__drop'}
        onClick={() => input.current?.click()}
        onDragOver={(e) => e.preventDefault()}
        onDrop={(e) => {
          e.preventDefault();
          choose(e.dataTransfer.files[0]);
        }}
      >
        <Icon name="file" size={20} />
        {file ? (
          <>
            <strong>{file.name}</strong>
            {problem?.inline ? <small className="area-import__error">{problem.inline}</small> : <small>{fileSize(file.size)}</small>}
          </>
        ) : (
          <>
            <strong>Chọn tập tin .xlsx</strong>
            <small>Kéo thả tập tin vào đây hoặc bấm để chọn</small>
          </>
        )}
      </button>
      {problem && <Alert tone="danger" title={problem.title}>{problem.message}</Alert>}
      {saveError && <Alert tone="danger" title={saveError.title}>{saveError.message}</Alert>}
    </Dialog>
  );
}

/** Kết quả lượt nhập; dòng hợp lệ lúc kiểm tra nhưng lỗi lúc lưu được nêu riêng. */
export function AreaImportSummary({ result, checked }: { result: AreaImportResult; checked: AreaImportCheck }) {
  const [reportFailed, setReportFailed] = useState(false);
  const wasValid = new Set(checked.rows.filter((r) => r.valid).map((r) => r.row));
  const changed = result.rows.filter((r) => !r.valid && wasValid.has(r.row));
  const title = `Đã nhập ${result.createdCount} khu vực, ${result.errorCount} dòng lỗi`;
  const unlocated = result.rows.filter((r) => r.valid && r.note).length;
  const located = unlocated > 0 ? ` ${unlocated} khu vực chưa có tọa độ vì không tìm được từ địa chỉ, chọn vị trí trên bản đồ ở màn hình sửa khu vực.` : '';
  const report = (
    <>
      <button type="button" className="alert__link" onClick={async () => {
        setReportFailed(false);
        try { await areaImportApi.report(result.importCode); }
        catch { setReportFailed(true); }
      }}>
        Tải báo cáo kết quả
      </button>
      {reportFailed && <p className="area-inline-error" role="alert">Không tải được báo cáo kết quả. Vui lòng thử lại.</p>}
    </>
  );
  if (changed.length > 0) {
    const [first] = changed;
    const more = changed.length > 1 ? ` và ${changed.length - 1} dòng khác` : '';
    return (
      <Alert tone="warning" title={title} action={report}>
        Dòng {first.row} ({first.code}){more} chuyển sang Lỗi vì {first.note?.toLowerCase()}. Các dòng còn hợp lệ vẫn được tạo.{located}
      </Alert>
    );
  }
  return (
    <Alert tone="success" title={title} action={report}>
      Lượt nhập {result.importCode} · {result.fileName} · {result.importedBy} · {formatDateTime(result.importedAt)}. Mỗi khu vực mới có nhật ký
      "Tạo mới" ghi nguồn là lượt nhập.{located}
    </Alert>
  );
}
