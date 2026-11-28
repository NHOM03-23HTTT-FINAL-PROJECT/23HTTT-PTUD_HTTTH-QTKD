import { useEffect, useRef, useState } from 'react';
import { outputsApi } from '../api/outputsApi';
import { toDraft, type OutputFields } from '../utils/outputForm';
import { useOutputRequest } from './useOutputRequest';

export function useOutputInput(contractId: string, fields: OutputFields, change: (patch: Partial<OutputFields>) => void,
  lineId = '', originalPerformedAt?: string | null) {
  const performedAt = fields.performedAt ? toDraft(fields, originalPerformedAt).performedAt : '';
  const key = `${contractId}|${lineId}|${performedAt}`;
  const request = useOutputRequest(signal => contractId || lineId
    ? outputsApi.inputOptions(contractId, performedAt, lineId, signal) : Promise.resolve(undefined), key);
  const [notice, setNotice] = useState('');
  const changeRef = useRef(change);
  changeRef.current = change;
  const options = request.result;
  const displayOptions = options ?? request.previousResult;
  const service = options?.services.find(x => x.id === fields.serviceId);
  const areas = options?.areas.filter(x => options.pairs.some(p => p.serviceId === fields.serviceId && p.areaId === x.id)) ?? [];
  const validPair = !!options?.pairs.some(p => p.serviceId === fields.serviceId && (p.areaId ?? '') === fields.areaId);
  useEffect(() => { setNotice(''); }, [key]);
  useEffect(() => {
    if (!options || !fields.performedAt) return;
    const patch: Partial<OutputFields> = {};
    if (fields.serviceId && !service) { patch.serviceId = ''; patch.areaId = ''; patch.unit = ''; }
    else if (fields.areaId && !areas.some(x => x.id === fields.areaId)) patch.areaId = '';
    if (Object.keys(patch).length) {
      changeRef.current(patch);
      setNotice('Đã bỏ dịch vụ hoặc khu vực không còn phù hợp. Vui lòng chọn lại và kiểm tra dữ liệu.');
    }
    // The server response and selected IDs determine reconciliation, not callback identity.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [options, fields.serviceId, fields.areaId, fields.performedAt]);
  const displayAreas = displayOptions?.areas.filter(x => displayOptions.pairs.some(p => p.serviceId === fields.serviceId && p.areaId === x.id)) ?? [];
  return { ...request, options, displayOptions: displayOptions ? { ...displayOptions, areas: displayAreas } : undefined,
    areas, notice, ready: !!options && !request.pending && !request.error && !options.error && !!fields.performedAt && !!service && validPair };
}
