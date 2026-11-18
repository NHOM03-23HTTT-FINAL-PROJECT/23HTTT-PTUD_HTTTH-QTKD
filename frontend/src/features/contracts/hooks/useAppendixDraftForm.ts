import { useEffect, useRef, useState } from 'react';
import { useUnsavedChanges } from '@/app/providers/SessionProvider';
import type { AppendixDraft } from '../types/appendix';
import { validateAppendixDraft, type AppendixErrors } from '../utils/appendixValidation';

export function useAppendixDraftForm(initial: AppendixDraft) {
  const initialRef = useRef(initial);
  const [draft, setDraft] = useState<AppendixDraft>(initial);
  const [attempted, setAttempted] = useState(false);
  const [serverErrors, setServerErrors] = useState<AppendixErrors>({});
  const dirty = JSON.stringify(draft) !== JSON.stringify(initialRef.current);
  useUnsavedChanges(dirty ? `Phụ lục – ${draft.title.trim() || 'chưa nhập tên'}` : null);
  useEffect(() => {
    if (!dirty) return;
    const warn = (event: BeforeUnloadEvent) => { event.preventDefault(); event.returnValue = ''; };
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, [dirty]);
  function setField<K extends keyof AppendixDraft>(field: K, value: AppendixDraft[K]) {
    setDraft(current => ({ ...current, [field]: value }));
    setServerErrors(current => { const next = { ...current }; delete next[field]; return next; });
  }
  function reset(next: AppendixDraft) { initialRef.current = next; setDraft(next); setAttempted(false); setServerErrors({}); }
  return { draft, setDraft, setField, dirty, reset, setAttempted, setServerErrors,
    errors: { ...(attempted ? validateAppendixDraft(draft) : {}), ...serverErrors } as AppendixErrors };
}
