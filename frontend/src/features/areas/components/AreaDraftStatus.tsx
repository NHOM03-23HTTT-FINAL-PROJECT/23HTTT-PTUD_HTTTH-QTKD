import { useState } from 'react';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { formatDateTime, formatTime } from '@/utils/format';
import type { useAreaAutosave } from '../hooks/useAreaAutosave';

type Autosave = ReturnType<typeof useAreaAutosave>;

/** Dòng trạng thái lưu nháp, khôi phục, bỏ bản nháp và các xung đột của bản nháp trên biểu mẫu khu vực. */
export function AreaDraftStatus({ autosave }: { autosave: Autosave }) {
  const [confirming, setConfirming] = useState(false);
  const { status, savedAt, restoredAt, stale, conflict } = autosave;

  async function discard() {
    setConfirming(false);
    await autosave.discard();
  }

  const discardAction = confirming ? (
    <span className="area-draft__confirm">
      Bỏ bản nháp và trả biểu mẫu về ban đầu?
      <Button variant="secondary" onClick={() => void discard()}>Bỏ bản nháp</Button>
      <Button variant="secondary" onClick={() => setConfirming(false)}>Giữ lại</Button>
    </span>
  ) : (
    <button type="button" className="area-draft__link" onClick={() => setConfirming(true)}>Bỏ bản nháp</button>
  );

  if (stale) {
    return (
      <Alert tone="warning" title="Hồ sơ đã thay đổi sau khi bạn lưu nháp" action={discardAction}>
        Bản nháp lưu lúc {formatDateTime(stale.savedAt)} không được áp lên hồ sơ. Các giá trị bạn đã nhập:{' '}
        {[stale.values.areaName, stale.values.areaType, stale.values.coordinates, stale.values.technicalDescription]
          .filter(Boolean)
          .join(' · ') || 'không có'}
        .
      </Alert>
    );
  }

  if (conflict) {
    return (
      <Alert
        tone="warning"
        title="Bản nháp này đã được cập nhật ở nơi khác"
        action={
          <>
            <Button variant="secondary" onClick={autosave.takeLatest}>Dùng bản mới nhất</Button>
            <Button variant="secondary" onClick={autosave.keepMine}>Giữ bản của tôi</Button>
          </>
        }
      >
        Bản nháp đã được lưu từ tab hoặc máy khác lúc {formatDateTime(conflict.savedAt)}.
      </Alert>
    );
  }

  const state =
    status === 'saving' ? 'Đang lưu nháp…'
      : status === 'retrying' ? 'Chưa lưu được nháp, đang thử lại'
        : savedAt ? `Đã lưu nháp lúc ${formatTime(savedAt)}`
          : null;
  if (!restoredAt && !state) return null;

  return (
    <p className={status === 'retrying' ? 'area-draft area-draft--error' : 'area-draft'} role="status">
      {restoredAt && <span>Đã khôi phục bản nháp lưu lúc {formatDateTime(restoredAt)}.</span>}
      {state && <span>{state}</span>}
      {(restoredAt || savedAt) && discardAction}
    </p>
  );
}
