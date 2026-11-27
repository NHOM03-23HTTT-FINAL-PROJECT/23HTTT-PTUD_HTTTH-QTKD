import { useEffect, useState } from 'react';
import { outputError } from '../utils/outputErrors';

export function useOutputRequest<T>(load: () => Promise<T>, key = '') {
  const [result, setResult] = useState<T>();
  const [error, setError] = useState('');
  const [pending, setPending] = useState(true);
  const [attempt, setAttempt] = useState(0);
  useEffect(() => {
    let current = true;
    setPending(true);
    setError('');
    load().then(value => { if (current) setResult(value); })
      .catch(failure => { if (current) setError(outputError(failure)); })
      .finally(() => { if (current) setPending(false); });
    return () => { current = false; };
    // The key identifies the request, including its filters.
  }, [key, attempt]);
  return { result, error, pending, retry: () => setAttempt(value => value + 1) };
}
