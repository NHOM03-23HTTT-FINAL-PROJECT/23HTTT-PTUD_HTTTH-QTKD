import { useEffect, useState } from 'react';
import { outputError } from '../utils/outputErrors';

export function useOutputRequest<T>(load: (signal: AbortSignal) => Promise<T>, key = '') {
  const [state, setState] = useState<{ key: string; attempt: number; result?: T; previous?: T; error: string; pending: boolean }>();
  const [attempt, setAttempt] = useState(0);
  useEffect(() => {
    let current = true;
    const controller = new AbortController();
    setState(old => ({ key, attempt, previous: old?.result ?? old?.previous, error: '', pending: true }));
    load(controller.signal).then(result => {
      if (current) setState({ key, attempt, result, previous: result, error: '', pending: false });
    }).catch(failure => {
      if (current) setState(old => ({ key, attempt, previous: old?.previous, error: outputError(failure), pending: false }));
    });
    return () => { current = false; controller.abort(); };
    // The key identifies the request, including its filters.
  }, [key, attempt]);
  const fresh = state?.key === key && state.attempt === attempt;
  return { result: fresh ? state.result : undefined, previousResult: state?.result ?? state?.previous,
    error: fresh ? state.error : '', pending: !fresh || state.pending,
    retry: () => setAttempt(value => value + 1) };
}
