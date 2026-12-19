import { useResource } from '@/hooks/useResource';
import { outputError } from '../utils/outputErrors';

export function useOutputRequest<T>(load: (signal: AbortSignal) => Promise<T>, key = '', describeError = outputError) {
  return useResource(load, key, describeError);
}
