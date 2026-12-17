import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { NotificationToast, type AlertTone } from './Alert';
import './Toast.css';

type ToastMessage = {
  id: number;
  title: string;
  description?: string;
  appearance?: 'output-decision';
  tone?: AlertTone;
  autoDismissMs?: number | null;
};

type ToastContextValue = {
  showToast: (toast: Omit<ToastMessage, 'id'>) => void;
};

const ToastContext = createContext<ToastContextValue | null>(null);

const AUTO_DISMISS_MS = 6000;

export function ToastProvider({ children }: { children: ReactNode }) {
  const [toasts, setToasts] = useState<ToastMessage[]>([]);

  const dismiss = useCallback((id: number) => {
    setToasts((current) => current.filter((t) => t.id !== id));
  }, []);

  // Mỗi lần chỉ hiển thị một toast (như frame 05.x); toast mới thay toast cũ.
  const showToast = useCallback((toast: Omit<ToastMessage, 'id'>) => {
    setToasts([{ ...toast, id: Date.now() + Math.random() }]);
  }, []);

  const value = useMemo(() => ({ showToast }), [showToast]);

  return (
    <ToastContext.Provider value={value}>
      {children}
      <div className="toast-region" id="app-toast-region">
        {toasts.map((toast) => (
          <ToastItem key={toast.id} toast={toast} onDismiss={dismiss} />
        ))}
      </div>
    </ToastContext.Provider>
  );
}

function ToastItem({ toast, onDismiss }: { toast: ToastMessage; onDismiss: (id: number) => void }) {
  useEffect(() => {
    const duration = toast.autoDismissMs === undefined ? AUTO_DISMISS_MS : toast.autoDismissMs;
    if (duration === null) return;
    const timer = window.setTimeout(() => onDismiss(toast.id), duration);
    return () => window.clearTimeout(timer);
  }, [toast.id, toast.autoDismissMs, onDismiss]);

  return <NotificationToast tone={toast.tone ?? 'success'} title={toast.title} onDismiss={() => onDismiss(toast.id)}>
    {toast.description}
  </NotificationToast>;
}

export function useToast() {
  const context = useContext(ToastContext);
  if (!context) throw new Error('useToast phải dùng bên trong ToastProvider');
  return context;
}
