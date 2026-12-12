import { Icon } from '@/components/icon/Icon';
import '../pages/SigningProgress.css';

export function SigningMilestones({ approved, sessionCreated, signing, bothSigned, completed }: {
  approved: boolean;
  sessionCreated: boolean;
  signing: boolean;
  bothSigned: boolean;
  completed: boolean;
}) {
  const current = !approved ? 0 : !sessionCreated ? 1 : !signing ? -1 : bothSigned ? 3 : 2;
  const done = [approved, sessionCreated, bothSigned, completed];
  return <ol className="signing-workspace__steps">{['Phê duyệt', 'Tạo phiên ký', 'Ký hai bên', 'Hoàn tất ký'].map((label, index) => {
    const state = done[index] ? 'done' : index === current ? 'current' : 'waiting';
    return <li key={label} data-state={state} aria-current={state === 'current' ? 'step' : undefined}>
      <span aria-hidden="true">{state === 'done' ? <Icon name="check" size={14} /> : index + 1}</span>
      <strong>{label}</strong><small>{state === 'done' ? 'Hoàn tất' : state === 'current' ? 'Đang thực hiện' : 'Chưa thực hiện'}</small>
    </li>;
  })}</ol>;
}
