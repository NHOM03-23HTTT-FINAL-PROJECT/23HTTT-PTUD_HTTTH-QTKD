import type { OutputDraft } from '../types/output';

export type OutputFields = { serviceId: string; areaId: string; unit: string; quantity: string; performedAt: string };

export const formDate = (utc: string | null) => utc ? new Date(new Date(utc).getTime() + 7 * 3_600_000).toISOString().slice(0, 16) : '';

export function toDraft(fields: OutputFields): OutputDraft {
  return { ...fields, areaId: fields.areaId || null, quantity: Number(fields.quantity), performedAt: `${fields.performedAt}:00+07:00` };
}
