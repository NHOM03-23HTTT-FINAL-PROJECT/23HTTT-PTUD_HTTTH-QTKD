import { useEffect, useLayoutEffect, useRef, useState, type ReactNode } from 'react';
import { createPortal } from 'react-dom';
import { Icon, type IconName } from '@/components/icon/Icon';
import './Alert.css';

export type AlertTone = 'info' | 'success' | 'warning' | 'danger';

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
  autoDismissMs?: number;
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
  useEffect(() => {
    if (!props.autoDismissMs) return;
    const timer = window.setTimeout(() => setDismissed(true), props.autoDismissMs);
    return () => window.clearTimeout(timer);
  }, [props.autoDismissMs]);
  return dismissed ? null : <NotificationToast {...props} onDismiss={() => setDismissed(true)} />;
}

export function NotificationToast({ tone, title, children, action, onDismiss }: AlertProps & { onDismiss: () => void }) {
  return (
    <div className={`notification-toast notification-toast--${tone}`}>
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
