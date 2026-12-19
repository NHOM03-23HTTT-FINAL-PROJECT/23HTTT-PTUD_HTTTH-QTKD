import { useCallback, useRef, useState } from 'react';
import { useAuth } from '@/app/providers/AuthProvider';
import type { SignOutReason } from '@/lib/auth/signOutNotice';
import { customersApi } from '../api/customersApi';
import {
  UpdateCustomerError,
  type Customer,
  type CustomerConflict,
  type CustomerFieldErrors,
  type EditableCustomerDraft,
  type EditableCustomerField,
  type UpdateCustomerResult,
} from '../types/customer';
import { diffCustomer, EDITABLE_FIELDS, REASON_REQUIRED_MESSAGE, sameValue, toEditableDraft } from '../utils/customerChanges';
import { useTouched } from '@/hooks/useTouched';
import { filledFields, isOnlyMissingContact, normalizeCustomerDraft, touchedErrors, validateCustomerDraft } from '../utils/customerValidation';

type ServerAlert =
  | { kind: 'no-changes' } // 02.6 – A6.1
  | { kind: 'server-invalid' }
  | { kind: 'request-changed' }
  | { kind: 'save-failed' } // 02.8 – A6.2
  | { kind: 'network' } // 02.8 – A6.3
  | { kind: 'forbidden' } // 02.8 – A5.5
  | { kind: 'not-found' } // 02.8 – A5.5
  | { kind: 'immutable' } // 02.8 – A5.4
  | { kind: 'reloaded'; version: number; overlapped: EditableCustomerField[] }; // sau 02.4

export type EditCustomerAlert =
  | ServerAlert
  | { kind: 'invalid'; count: number } // 02.2
  | { kind: 'no-contact' }; // 02.3

export type EditFieldErrors = CustomerFieldErrors & { reason?: string };

type Options = {
  hasPersonChannel?: boolean;
  onUpdated: (result: UpdateCustomerResult) => void;
  onSessionEnded: (reason: SignOutReason) => void;
};

function newIdempotencyKey() {
  return typeof crypto.randomUUID === 'function' ? crypto.randomUUID() : `${Date.now()}-${Math.random()}`;
}

function normalizeEditable(values: EditableCustomerDraft): EditableCustomerDraft {
  return toEditableDraft(normalizeCustomerDraft({ ...values, taxCode: '' }));
}

/** Trạng thái biểu mẫu UC-CUS-02 · Cập nhật thông tin khách hàng (frame 02.1 → 02.9). */
export function useEditCustomerForm(initial: Customer, { onUpdated, onSessionEnded, hasPersonChannel }: Options) {
  const { user } = useAuth();
  // Phiên bản đang sửa; đổi sang bản mới nhất khi người dùng chọn tải lại sau xung đột.
  const [baseline, setBaseline] = useState<Customer>(initial);
  const [values, setValues] = useState<EditableCustomerDraft>(() => toEditableDraft(initial));
  const [reason, setReason] = useState('');
  const [attempted, setAttempted] = useState(false);
  const { touched, touch, reset: resetTouched } = useTouched<EditableCustomerField | 'reason'>();
  const [serverAlert, setServerAlert] = useState<ServerAlert | null>(null);
  const [conflict, setConflict] = useState<CustomerConflict | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const inFlight = useRef(false);
  const idempotencyKey = useRef(newIdempotencyKey());

  const setField = useCallback(<K extends EditableCustomerField>(field: K, value: EditableCustomerDraft[K]) => {
    setValues((current) => ({ ...current, [field]: value }));
  }, []);

  const saved = toEditableDraft(baseline);
  const changes = diffCustomer(saved, values);
  const changedFields = new Set(changes.map((c) => c.field));

  const allErrors = validateCustomerDraft({ ...values, taxCode: baseline.taxCode }, hasPersonChannel);
  const missingReason = reason.trim() ? undefined : REASON_REQUIRED_MESSAGE;
  const errors: EditFieldErrors = attempted ? { ...allErrors, reason: missingReason }
    : { ...touchedErrors(allErrors, touched), reason: touched.has('reason') ? missingReason : undefined };
  // Banner tổng hợp chỉ hiện sau khi bấm lưu.
  const fieldErrors: CustomerFieldErrors = attempted ? allErrors : {};
  const reasonError = attempted ? missingReason : undefined;
  const errorCount = Object.keys(fieldErrors).length + (reasonError ? 1 : 0);

  let alert: EditCustomerAlert | null = serverAlert;
  if (serverAlert?.kind === 'no-changes' && changes.length > 0) alert = null;
  if (errorCount > 0) {
    alert = isOnlyMissingContact(fieldErrors) && !reasonError ? { kind: 'no-contact' } : { kind: 'invalid', count: errorCount };
  }

  async function submit(): Promise<'updated' | 'invalid' | 'rejected' | 'busy'> {
    if (inFlight.current || !user) return 'busy';
    // A6.1: không có thay đổi thì không gửi, không tạo lịch sử giả.
    if (changes.length === 0) {
      setServerAlert({ kind: 'no-changes' });
      return 'rejected';
    }
    setAttempted(true);
    const invalid =
      Object.keys(validateCustomerDraft({ ...values, taxCode: baseline.taxCode }, hasPersonChannel)).length > 0 || !reason.trim();
    if (invalid) return 'invalid';

    inFlight.current = true;
    setSubmitting(true);
    setServerAlert(null);
    try {
      const result = await customersApi.update({
        userId: user.id,
        signedInAt: user.signedInAt,
        idempotencyKey: idempotencyKey.current,
        code: baseline.code,
        baseVersion: baseline.version,
        draft: values,
        reason,
      });
      onUpdated(result);
      return 'updated';
    } catch (error) {
      if (!(error instanceof UpdateCustomerError)) {
        setServerAlert({ kind: 'network' });
        return 'rejected';
      }
      switch (error.code) {
        case 'SESSION_ENDED':
          onSessionEnded(error.sessionStatus ?? 'expired');
          break;
        case 'CONFLICT':
          setConflict(error.conflict!);
          break;
        case 'NO_CHANGES':
          setServerAlert({ kind: 'no-changes' });
          break;
        case 'SAVE_FAILED':
          setServerAlert({ kind: 'save-failed' });
          break;
        case 'FORBIDDEN':
          setServerAlert({ kind: 'forbidden' });
          break;
        case 'NOT_FOUND':
          setServerAlert({ kind: 'not-found' });
          break;
        case 'IMMUTABLE_FIELD':
          setServerAlert({ kind: 'immutable' });
          break;
        case 'IDEMPOTENCY_KEY_REUSED':
          setServerAlert({ kind: 'request-changed' });
          break;
        case 'VALIDATION':
          setServerAlert({ kind: 'server-invalid' });
          return 'invalid';
        default:
          setServerAlert({ kind: 'network' });
      }
      return 'rejected';
    } finally {
      inFlight.current = false;
      setSubmitting(false);
    }
  }

  /**
   * 02.4 → tải lại: lấy bản mới nhất làm phiên bản đang sửa. Thay đổi của mình ở trường người khác không sửa được
   * giữ lại để đối chiếu; trường cả hai cùng sửa lấy theo bản mới nhất. Người dùng vẫn phải bấm lưu lại.
   */
  function reloadLatest() {
    if (!conflict) return;
    const { latest } = conflict;
    const latestDraft = toEditableDraft(latest);
    const mine = normalizeEditable(values);
    const next = { ...latestDraft } as Record<EditableCustomerField, unknown>;
    const overlapped: EditableCustomerField[] = [];
    for (const field of EDITABLE_FIELDS) {
      const mineChanged = !sameValue(saved[field], mine[field]);
      const otherChanged = !sameValue(saved[field], latestDraft[field]);
      if (mineChanged && !otherChanged) next[field] = values[field];
      else if (mineChanged && otherChanged && !sameValue(mine[field], latestDraft[field])) overlapped.push(field);
    }
    setBaseline(latest);
    setValues(next as EditableCustomerDraft);
    setConflict(null);
    setServerAlert({ kind: 'reloaded', version: latest.version, overlapped });
    // Lần lưu sau là thao tác mới trên phiên bản mới.
    idempotencyKey.current = newIdempotencyKey();
  }

  return {
    baseline,
    values,
    reason,
    errors,
    alert,
    changes,
    changedFields,
    conflict,
    submitting,
    dirty: changes.length > 0 || reason.trim() !== '',
    setField,
    setReason,
    leaveField: touch,
    restore: (next: EditableCustomerDraft, nextReason: string) => { setValues(next); setReason(nextReason); setAttempted(false); resetTouched(filledFields(next)); },
    submit,
    reloadLatest,
    acceptDirectory: (latest: Customer) => {
      // If someone else changed a general field, keep the old version for normal conflict review.
      const generalChanged = EDITABLE_FIELDS.some(f => f !== 'contactName' && f !== 'contactTitle' && !sameValue(baseline[f], latest[f]));
      if (generalChanged || latest.version < baseline.version) return;
      setBaseline(latest);
      setValues(v => ({ ...v, contactName: latest.contactName, contactTitle: latest.contactTitle }));
    },
    closeConflict: () => setConflict(null),
  };
}
