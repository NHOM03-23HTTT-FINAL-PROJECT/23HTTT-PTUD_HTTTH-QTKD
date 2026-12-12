import { useCallback, useEffect, useRef, useState } from 'react';
import { useAuth } from '@/app/providers/AuthProvider';
import { areasApi } from '../api/areasApi';
import type { AreaRecordData, AreaRecordGroup } from '../types/area';

export type RecordState<T> = { status: 'loading' } | { status: 'ok'; data: T } | { status: 'error' };

export type AreaRecordsState = { [G in AreaRecordGroup]: RecordState<AreaRecordData[G]> };

const GROUPS: AreaRecordGroup[] = ['services', 'staff', 'priceLists', 'contracts'];

const LOADING: AreaRecordsState = {
  services: { status: 'loading' },
  staff: { status: 'loading' },
  priceLists: { status: 'loading' },
  contracts: { status: 'loading' },
};

const _cache = new Map<string, AreaRecordsState>();

/**
 * Tải thông tin liên kết của khu vực (UC-ARE-13 tab 2–5). Mỗi nhóm tải và báo lỗi độc lập: module Bảng giá lỗi chỉ làm
 * tab Bảng giá báo lỗi, header và các tab khác vẫn hiển thị (13.8).
 */
export function useAreaRecords(areaId: string, canViewPrices: boolean, canViewContracts: boolean) {
  const { user } = useAuth();
  const userId = user?.id;
  const signedInAt = user?.signedInAt;
  // Theo phiên đăng nhập: tài khoản khác không được thấy dữ liệu và số đếm đã tải của người trước.
  const cacheKey = `${userId}:${signedInAt}:${areaId}:${canViewPrices}:${canViewContracts}`;
  const [state, setState] = useState<AreaRecordsState>(() => _cache.get(cacheKey) || LOADING);
  const generation = useRef(0);

  const load = useCallback(
    (group: AreaRecordGroup, retry = false) => {
      if (!userId || !signedInAt) return;
      const current = generation.current;
      setState((s) => {
        const next = { ...s, [group]: { status: 'loading' } };
        _cache.set(cacheKey, next);
        return next;
      });
      areasApi
        .getRecords(userId, signedInAt, areaId, group, retry)
        .then((data) => {
          if (current === generation.current) {
            setState((s) => {
              const next = { ...s, [group]: { status: 'ok', data } };
              _cache.set(cacheKey, next);
              return next;
            });
          }
        })
        .catch(() => {
          if (current === generation.current) {
            setState((s) => {
              const next = { ...s, [group]: { status: 'error' } };
              _cache.set(cacheKey, next);
              return next;
            });
          }
        });
    },
    [areaId, cacheKey, userId, signedInAt],
  );

  useEffect(() => {
    const groups = GROUPS.filter(group => (group !== 'priceLists' || canViewPrices) && (group !== 'contracts' || canViewContracts));
    const cached = _cache.get(cacheKey);
    if (cached && groups.every((g) => cached[g].status === 'ok')) {
      setState(cached);
      return;
    }
    generation.current += 1;
    setState(LOADING);
    groups.forEach((group) => load(group));
  }, [cacheKey, canViewPrices, canViewContracts, load]);

  return { state, retry: (group: AreaRecordGroup) => load(group, true) };
}
