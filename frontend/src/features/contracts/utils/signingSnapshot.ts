type JsonObject = Record<string, unknown>;
const object = (value: unknown): JsonObject => value !== null && typeof value === 'object' && !Array.isArray(value) ? value as JsonObject : {};
function parse(value: unknown): JsonObject {
  if (typeof value !== 'string') return object(value);
  try { return object(JSON.parse(value)); } catch { return {}; }
}
const field = (value: JsonObject, key: string): unknown => value[key] ?? value[key[0].toLowerCase() + key.slice(1)];
const text = (value: JsonObject, key: string): string => { const v = field(value, key); return typeof v === 'string' || typeof v === 'number' ? String(v) : ''; };
const rows = (value: unknown): JsonObject[] => Array.isArray(value) ? value.map(object) : [];

export type SigningDocumentPreview = {
  code: string; title: string; parentCode: string; ownerId: string; isAppendix: boolean; effectiveFrom: string; effectiveTo: string;
  value: number | null; paymentTerms: string; content: string;
  customer: { name: string; taxCode: string; address: string; representative: string; contactName: string; email: string; phone: string };
  services: { serviceCode: string; serviceName: string; unit: string; areaCode: string; areaName: string; operation: string }[];
  attachments: { id: string; name: string; size: number }[];
  appendix: { reason: string; originalEndDate: string; newContractEndDate: string; termsBefore: string; termsAfter: string; otherName: string; otherBefore: string; otherAfter: string } | null;
};

/** Read only the presentation fields; never display raw JSON or attachment storage keys. */
export function readSigningSnapshot(snapshot: string): SigningDocumentPreview {
  const root = parse(snapshot), document = object(root.document), appendix = object(root.appendix);
  const isAppendix = Object.keys(appendix).length > 0 || field(document, 'DocumentType') === 1 || field(document, 'DocumentType') === 'Appendix';
  const customer = parse(field(document, 'CustomerSnapshot'));
  const value = Number(field(document, 'ContractValue'));
  return {
    code: text(document, 'ContractCode'), title: text(document, 'Title'), parentCode: text(root, 'parentCode'), ownerId: text(document, 'OwnerId'), isAppendix,
    effectiveFrom: text(appendix, 'EffectiveFrom') || text(document, 'StartDate'),
    effectiveTo: text(root, 'resolvedApplicableUntil') || text(appendix, 'ApplicableUntil') || text(document, 'EndDate'),
    value: Number.isFinite(value) && field(document, 'ContractValue') != null ? value : null,
    paymentTerms: text(document, 'PaymentTerms'), content: isAppendix ? '' : text(document, 'Content'),
    customer: { name: text(customer, 'Name'), taxCode: text(customer, 'TaxCode'), address: text(customer, 'Address'),
      representative: text(customer, 'Representative'), contactName: text(customer, 'ContactName'), email: text(customer, 'Email'), phone: text(customer, 'Phone') },
    services: rows(isAppendix ? root.adjustmentServices : root.services).map(item => ({ serviceCode: text(item, 'ServiceCode'),
      serviceName: text(item, 'ServiceName'), unit: text(item, 'Unit'), areaCode: text(item, 'AreaCode'),
      areaName: text(item, 'AreaName') || text(item, 'AreaNameSnapshot'), operation: text(item, 'Operation') })),
    attachments: rows(root.attachments).map(item => ({ id: text(item, 'AttachmentId'), name: text(item, 'FileName'), size: Number(field(item, 'FileSize')) || 0 })),
    appendix: isAppendix ? { reason: text(appendix, 'Reason'), originalEndDate: text(appendix, 'OriginalEndDate'), newContractEndDate: text(appendix, 'NewContractEndDate'),
      termsBefore: text(appendix, 'TermsBefore'), termsAfter: text(appendix, 'TermsAfter'), otherName: text(appendix, 'OtherName'),
      otherBefore: text(appendix, 'OtherBefore'), otherAfter: text(appendix, 'OtherAfter') } : null,
  };
}
