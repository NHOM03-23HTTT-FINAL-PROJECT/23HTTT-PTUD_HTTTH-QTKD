import { Alert, type AlertProps } from '@/components/feedback/Alert';
import { useToast } from '@/components/feedback/Toast';

export function PaymentAlert(props: AlertProps) {
  return <Alert {...props} />;
}

export function usePaymentToast() {
  return useToast();
}
