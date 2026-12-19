import { Button } from '@/components/button/Button';
import './InlineLoadError.css';

export function InlineLoadError({ message, onRetry }: { message: string; onRetry?: () => void }) {
  return <div className="inline-load-error">
    <p role="alert">{message}</p>
    {onRetry && <Button variant="secondary" onClick={onRetry}>Thử lại</Button>}
  </div>;
}
