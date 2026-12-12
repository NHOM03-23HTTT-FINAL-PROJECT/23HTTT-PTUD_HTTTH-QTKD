import { useEffect, useState } from 'react';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { outputError } from '../utils/outputErrors';

export function useOutputRequest<T>(
  load: (signal: AbortSignal) => Promise<T>,
  key = '',
  describeError = outputError,
) {
  const [state, setState] = useState<{ key: string; attempt: number; result?: T; previous?: T; error: string; status?: number; pending: boolean }>();
  const [attempt, setAttempt] = useState(0);
  useEffect(() => {
    let current = true;
    const controller = new AbortController();
    setState(old => ({ key, attempt, previous: old?.result ?? old?.previous, error: '', pending: true }));
    load(controller.signal).then(result => {
      if (current) setState({ key, attempt, result, previous: result, error: '', pending: false });
    }).catch(failure => {
      if (current) setState(old => ({ key, attempt, previous: old?.previous, error: describeError(failure),
        status: failure instanceof ApiError ? failure.status : undefined, pending: false }));
    });
    return () => { current = false; controller.abort(); };
    // The key identifies the request, including its filters.
  }, [key, attempt, describeError]);
  const fresh = state?.key === key && state.attempt === attempt;
  return { result: fresh ? state.result : undefined, previousResult: state?.result ?? state?.previous,
    error: fresh ? state.error : '', status: fresh ? state.status : undefined, pending: !fresh || state.pending,
    retry: () => setAttempt(value => value + 1) };
}
