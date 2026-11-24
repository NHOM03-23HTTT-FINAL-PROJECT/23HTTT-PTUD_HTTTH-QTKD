import type { AutosaveStatus } from '@/hooks/useAutosave';
import { formatTime } from '@/utils/format';

const TEXT: Record<Exclude<AutosaveStatus, 'idle' | 'saved'>, string> = {
  saving: 'Đang lưu nháp…',
  retrying: 'Chưa lưu được nháp, đang thử lại',
  conflict: 'Bản nháp này đã được cập nhật ở nơi khác',
};

export function AutosaveNote({ status, savedAt }: { status: AutosaveStatus; savedAt: Date | null }) {
  if (status === 'idle' || (status === 'saved' && !savedAt)) return null;
  return (
    <span className="autosave-note" role="status">
      {status === 'saved' && savedAt ? `Đã lưu nháp lúc ${formatTime(savedAt)}` : TEXT[status as keyof typeof TEXT]}
    </span>
  );
}
