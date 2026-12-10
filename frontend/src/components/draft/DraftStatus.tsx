import { useState, type ReactNode } from 'react';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import type { AutosaveStatus } from '@/hooks/useAutosave';
import { formatDateTime, formatTime } from '@/utils/format';
import './DraftStatus.css';

type NoteProps = { draft: { status: AutosaveStatus; savedAt: Date | null } };

/** Trạng thái tự lưu nháp: đặt đầu nhóm nút của tiêu đề trang hoặc hộp thoại. */
export function DraftNote({ draft: { status, savedAt } }: NoteProps) {
  const text =
    status === 'saving' ? 'Đang lưu nháp…'
      : status === 'retrying' ? 'Chưa lưu được nháp, đang thử lại'
        : status === 'saved' && savedAt ? `Đã lưu nháp lúc ${formatTime(savedAt)}`
          : null;
  if (!text) return null;
  return <span className={status === 'retrying' ? 'draft-note draft-note--error' : 'draft-note'} role="status">{text}</span>;
}

type BannerProps = {
  draft: {
    status: AutosaveStatus;
    restoredAt: Date | null;
    stale: { savedAt: Date } | null;
    discard: () => Promise<void>;
    useLatest: () => Promise<void>;
    keepMine: () => Promise<void>;
  };
  /** Các giá trị trong bản nháp cũ để người dùng sao chép khi hồ sơ đã đổi. */
  staleSummary?: ReactNode;
  disabled?: boolean;
};

/** Thông báo khôi phục, hồ sơ đã đổi hoặc xung đột bản nháp: đặt ngay dưới tiêu đề trang hoặc đầu hộp thoại. */
export function DraftBanner({ draft, staleSummary, disabled }: BannerProps) {
  const [confirming, setConfirming] = useState(false);
  const discardLink = (
    <button type="button" className="alert__link" disabled={disabled} onClick={() => setConfirming(true)}>Bỏ bản nháp</button>
  );

  let banner: ReactNode = null;
  if (draft.status === 'conflict') {
    banner = (
      <Alert
        tone="warning"
        title="Bản nháp đã thay đổi hoặc bị xóa ở nơi khác"
        action={<>
          <button type="button" className="alert__link" disabled={disabled} onClick={() => void draft.useLatest()}>Dùng bản mới nhất</button>{' · '}
          <button type="button" className="alert__link" disabled={disabled} onClick={() => void draft.keepMine()}>Giữ bản của tôi</button>
        </>}
      >
        Nội dung đang nhập vẫn được giữ trên biểu mẫu. Chọn dùng bản mới nhất hoặc chủ động lưu lại bản của bạn.
      </Alert>
    );
  } else if (draft.stale) {
    banner = (
      <Alert tone="warning" title="Hồ sơ đã thay đổi sau khi bạn lưu nháp" action={discardLink}>
        Bản nháp lưu lúc {formatDateTime(draft.stale.savedAt)} không được áp vào biểu mẫu.
        {staleSummary && <> Giá trị đã nhập: {staleSummary}</>}
      </Alert>
    );
  } else if (draft.restoredAt) {
    banner = <Alert tone="info" title={`Đã khôi phục bản nháp lưu lúc ${formatDateTime(draft.restoredAt)}`} action={discardLink} />;
  }

  return (
    <>
      {banner}
      {confirming && (
        <Dialog
          title="Bỏ bản nháp?"
          width={460}
          initialFocus="first"
          onClose={() => setConfirming(false)}
          actions={<>
            <Button variant="secondary" onClick={() => setConfirming(false)}>Giữ lại</Button>
            <Button variant="danger" onClick={() => { setConfirming(false); void draft.discard(); }}>Bỏ bản nháp</Button>
          </>}
        >
          <p className="dialog__body">Các thông tin đã lưu nháp sẽ bị xóa và biểu mẫu trở về ban đầu.</p>
        </Dialog>
      )}
    </>
  );
}
