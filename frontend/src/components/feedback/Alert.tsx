import { useEffect, useLayoutEffect, useRef, useState, type ReactNode } from 'react';
import { createPortal } from 'react-dom';
import { Icon, type IconName } from '@/components/icon/Icon';
import './Alert.css';

export type AlertTone = 'info' | 'success' | 'warning' | 'danger';

export const TOAST_TIMEOUT_MS: Record<AlertTone, number> = {
  success: 5000,
  info: 5000,
  warning: 7000,
  danger: 8000,
};

export const ACTION_TOAST_TIMEOUT_MS = 10000;

export function resolveToastDuration(tone: AlertTone, hasAction: boolean, duration?: number | null): number | null {
  if (duration === null) return null;
  if (typeof duration === 'number') return duration > 0 ? duration : null;
  const base = TOAST_TIMEOUT_MS[tone];
  return hasAction ? Math.max(base, ACTION_TOAST_TIMEOUT_MS) : base;
}

const TONE_ICON: Record<AlertTone, IconName> = {
  info: 'info',
  success: 'check',
  warning: 'alert',
  danger: 'x-circle',
};

export type AlertProps = {
  tone: AlertTone;
  title: string;
  children?: ReactNode;
  /** Liên kết/nút hành động dưới nội dung, ví dụ "Mở hồ sơ hiện có" (01.4). */
  action?: ReactNode;
  /** Thời gian tự ẩn (ms). Truyền null nếu cần giữ thông báo đến khi người dùng tự đóng. */
  autoDismissMs?: number | null;
};

export function Alert({ tone, title, children, action, autoDismissMs }: AlertProps) {
  const anchor = useRef<HTMLSpanElement>(null);
  const [host, setHost] = useState<HTMLElement | null>(null);
  useLayoutEffect(() => {
    const dialog = anchor.current?.closest('.dialog');
    setHost(dialog?.querySelector<HTMLElement>('[data-dialog-toasts]') ?? document.getElementById('app-toast-region'));
  }, []);

  return <>
    <span ref={anchor} hidden />
    {host && createPortal(<AlertToast key={JSON.stringify([tone, title, typeof children === 'string' ? children : null])}
      tone={tone} title={title} action={action} autoDismissMs={autoDismissMs}>{children}</AlertToast>, host)}
  </>;
}

function AlertToast(props: AlertProps) {
  const [dismissed, setDismissed] = useState(false);
  return dismissed ? null : <NotificationToast {...props} onDismiss={() => setDismissed(true)} />;
}

export function NotificationToast({ tone, title, children, action, autoDismissMs, onDismiss }: AlertProps & { onDismiss: () => void }) {
  const timeoutMs = resolveToastDuration(tone, Boolean(action), autoDismissMs);
  const [paused, setPaused] = useState(false);
  const hoveredRef = useRef(false);
  const focusedRef = useRef(false);
  const remainingRef = useRef<number | null>(timeoutMs);
  const startedAtRef = useRef<number>(0);
  const dismissRef = useRef(onDismiss);
  dismissRef.current = onDismiss;

  useEffect(() => {
    remainingRef.current = timeoutMs;
  }, [timeoutMs]);

  useEffect(() => {
    if (paused || remainingRef.current == null) return;
    const delay = remainingRef.current;
    if (delay <= 0) {
      dismissRef.current();
      return;
    }
    startedAtRef.current = Date.now();
    const timer = window.setTimeout(() => {
      remainingRef.current = 0;
      dismissRef.current();
    }, delay);
    return () => {
      window.clearTimeout(timer);
      if (remainingRef.current != null && remainingRef.current > 0) {
        const elapsed = Date.now() - startedAtRef.current;
        const grace = Math.min(1000, timeoutMs ?? 1000);
        remainingRef.current = Math.max(grace, delay - elapsed);
      }
    };
  }, [paused, timeoutMs]);

  const syncPaused = () => setPaused(hoveredRef.current || focusedRef.current);

  return (
    <div
      className={`notification-toast notification-toast--${tone}`}
      onMouseEnter={() => { hoveredRef.current = true; syncPaused(); }}
      onMouseLeave={() => { hoveredRef.current = false; syncPaused(); }}
      onFocus={() => { focusedRef.current = true; syncPaused(); }}
      onBlur={(e) => {
        if (!e.currentTarget.contains(e.relatedTarget as Node | null)) {
          focusedRef.current = false;
          syncPaused();
        }
      }}
    >
      <span className="notification-toast__icon"><Icon name={TONE_ICON[tone]} size={16} /></span>
      <div className="notification-toast__text" role={tone === 'danger' || tone === 'warning' ? 'alert' : 'status'}>
        <p className="alert__title">{title}</p>
        {children && <div className="alert__body">{children}</div>}
      </div>
      {action && <div className="notification-toast__action">{action}</div>}
      <button type="button" className="notification-toast__close" onClick={onDismiss}
        aria-label={action ? 'Đóng thông báo' : undefined} title={action ? 'Đóng thông báo' : undefined}>
        {action ? <Icon name="x" size={16} /> : 'Đóng'}
      </button>
    </div>
  );
}
