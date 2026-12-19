import { useCallback, useRef, useState } from 'react';
import { apiRequest } from '@/lib/http/client';
import { normalizeTaxCode } from '@/utils/contactRules';

/** Cảnh báo trùng mã số thuế trước khi lưu. Kiểm tra lỗi thì im lặng: lúc lưu backend vẫn kiểm tra lại. */
export function useTaxCodeCheck() {
  const [taken, setTaken] = useState<string | null>(null);
  const latest = useRef('');
  const check = useCallback(async (value: string) => {
    const code = normalizeTaxCode(value);
    latest.current = code ?? '';
    if (!code) return;
    try {
      const result = await apiRequest<{ taken: boolean }>(`/customers/tax-code-check?taxCode=${code}`);
      if (latest.current === code) setTaken(result.taken ? code : null);
    } catch { /* Lúc lưu vẫn kiểm tra lại. */ }
  }, []);
  const reset = useCallback(() => { latest.current = ''; setTaken(null); }, []);
  return { check, reset, isTaken: (value: string) => taken !== null && normalizeTaxCode(value) === taken };
}
