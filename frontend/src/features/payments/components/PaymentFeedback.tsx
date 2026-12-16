import { Alert, type AlertProps, type AlertTone } from '@/components/feedback/Alert';
import { useToast } from '@/components/feedback/Toast';

function dismissAfter(tone: AlertTone) {
  if (tone === 'success') return 5000;
  if (tone === 'info') return 8000;
  return null;
}

export function PaymentAlert(props: AlertProps) {
  return <Alert {...props} autoDismissMs={dismissAfter(props.tone) ?? undefined} />;
}

export function usePaymentToast() {
  const { showToast } = useToast();
  return {
    showToast: (message: Parameters<typeof showToast>[0]) => showToast({
      ...message,
      autoDismissMs: dismissAfter(message.tone ?? 'success'),
    }),
  };
}
