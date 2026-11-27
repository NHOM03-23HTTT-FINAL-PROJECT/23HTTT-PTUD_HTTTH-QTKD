import { useCallback, useEffect, useRef, useState } from 'react';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { priceListsApi } from '../api/priceListsApi';
import type { PriceListDraft } from '../types/priceList';

export type AutosaveStatus = 'idle' | 'saving' | 'saved' | 'error' | 'blocked';

const DELAY_MS = 2000;

type Input = { contractCode: string; scopeValue: string; draft: PriceListDraft; enabled: boolean };

const hasContent = ({ scopeValue, draft }: Input) =>
  scopeValue !== '' || draft.effectiveFrom !== '' || draft.effectiveTo !== '' || draft.lines.some((line) => line.unitPrice !== '');

/** Tự lưu bản nháp bảng giá lên máy chủ sau mỗi lần nhập (gộp trong 2 giây) và khi rời tab. */
export function usePriceListAutosave(input: Input) {
  const [status, setStatus] = useState<AutosaveStatus>('idle');
  const [savedAt, setSavedAt] = useState<Date | null>(null);
  const latest = useRef(input);
  latest.current = input;
  const target = useRef<{ code: string; version: number; contractCode: string } | null>(null);
  const timer = useRef<number>();
  const inflight = useRef<Promise<void>>(Promise.resolve());

  const save = useCallback((keepalive = false, force = false) => {
    window.clearTimeout(timer.current);
    const run = async () => {
      const current = latest.current;
      if ((!force && !current.enabled) || !current.contractCode || !hasContent(current)) return;
      setStatus('saving');
      try {
        const result = await priceListsApi.autosave(current.contractCode,
          { code: target.current?.code ?? null, baseVersion: target.current?.version ?? null, draft: current.draft }, keepalive);
        target.current = { ...result, contractCode: current.contractCode };
        setSavedAt(new Date());
        setStatus('saved');
      } catch (error) {
        setStatus(error instanceof ApiError && error.code === 'PRICE_LIST_EXISTS' ? 'blocked' : 'error');
      }
    };
    inflight.current = inflight.current.then(run);
    return inflight.current;
  }, []);

  const key = JSON.stringify([input.contractCode, input.scopeValue, input.draft, input.enabled]);
  useEffect(() => {
    if (!latest.current.enabled || !hasContent(latest.current)) return;
    timer.current = window.setTimeout(() => void save(), DELAY_MS);
    return () => window.clearTimeout(timer.current);
  }, [key, save]);

  useEffect(() => {
    const onHide = () => { if (document.visibilityState === 'hidden') void save(true); };
    document.addEventListener('visibilitychange', onHide);
    return () => document.removeEventListener('visibilitychange', onHide);
  }, [save]);

  const discard = useCallback(async () => {
    window.clearTimeout(timer.current);
    await inflight.current;
    const code = target.current?.code;
    target.current = null;
    setStatus('idle');
    setSavedAt(null);
    if (code) await priceListsApi.discardDraft(code).catch(() => undefined);
  }, []);

  useEffect(() => {
    if (target.current && target.current.contractCode !== input.contractCode) void discard();
  }, [input.contractCode, discard]);

  return {
    status,
    savedAt,
    /** Dùng lại bản nháp đã có ở máy chủ cho các lần lưu tiếp theo. */
    adopt(code: string, version: number, contractCode: string, at: Date | null) {
      target.current = { code, version, contractCode };
      setSavedAt(at);
      setStatus('saved');
    },
    /** Lưu ngay và chờ xong để biết mã và phiên bản mới nhất. */
    async flush() { await save(false, true); return target.current; },
    discard,
  };
}
