import type { OutputDraft } from '../types/output';

export type OutputFields = { serviceId: string; areaId: string; unit: string; quantity: string; performedAt: string };

export const formDate = (utc: string | null) => utc ? new Date(new Date(utc).getTime() + 7 * 3_600_000).toISOString().slice(0, 19) : '';

export function toDraft(fields: OutputFields, originalPerformedAt?: string | null): OutputDraft {
  const localTime = fields.performedAt.length === 16 ? `${fields.performedAt}:00` : fields.performedAt;
  const performedAt = originalPerformedAt && fields.performedAt === formDate(originalPerformedAt)
    ? originalPerformedAt : `${localTime}+07:00`;
  return { ...fields, areaId: fields.areaId || null, quantity: Number(fields.quantity), performedAt };
}
