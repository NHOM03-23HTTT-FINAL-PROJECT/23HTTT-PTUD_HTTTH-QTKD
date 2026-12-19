import { ContractSection } from '@/features/contracts/components/ContractFormParts';
import '@/features/contracts/pages/Contracts.css';
import { Icon } from '@/components/icon/Icon';
import { useEffect, useMemo, useRef, useState } from 'react';
import { useContractStepScroll } from '@/features/contracts/hooks/useContractStepScroll';
import { Link } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { DraftBanner, DraftNote } from '@/components/draft/DraftStatus';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { InputField } from '@/components/form/InputField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { documentRequest } from '@/features/contracts/api/documentApi';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { useFormDraft } from '@/hooks/useFormDraft';
import { draftKeys, draftStore } from '@/lib/drafts/draftStore';
import { formatDate, formatDateTime } from '@/utils/format';
import { priceListsApi } from '../api/priceListsApi';
import { lineKey, PriceLineTable } from './PriceLineTable';
import { PriceListNotices } from './PriceListNotices';
import type { PriceListDraft, PriceListFull, PriceListOptions, PriceListUpdateResult } from '../types/priceList';
import { PRICE_LIST_STATUS_BADGE, priceListErrorMessage, priceListFieldErrors } from '../utils/priceListPresentation';

type Props = {
  data: PriceListFull;
  onCancel: () => void;
  onSaved: (result: PriceListUpdateResult) => void;
  onReload: () => void;
};

type ReviewerStep = { id: string; name: string; assigneeName: string | null; decision: string | null; comment: string | null; decidedAt: string | null };
type ReviewerRound = { id: string; result: string; submittedByName: string; submittedAt: string; steps: ReviewerStep[] };

const REASON_MAX = 2000;
const HANDLED = ['VALIDATION', 'PRICE_OVERLAP', 'NO_CHANGES', 'PRICE_LIST_CHANGED', 'PRICE_LIST_EXISTS', 'USE_NEW_VERSION'];

function toDraft(p: PriceListFull['priceList']): PriceListDraft {
  return {
    effectiveFrom: p.effectiveFrom,
    effectiveTo: p.effectiveTo,
    lines: p.lines.map((l) => ({ key: lineKey(), serviceId: l.serviceId, areaId: l.areaId ?? '', unit: l.unit, unitPrice: String(l.unitPrice), taxRate: String(l.taxRate) })),
  };
}

/** Những gì đang sửa trên biểu mẫu, giữ làm bản nháp. */
type EditDraftValues = { draft: PriceListDraft; reason: string };

/** Các giá trị đã nhập của bản nháp không còn áp được, để người dùng sao chép. */
const draftSummary = ({ draft, reason }: EditDraftValues) =>
  [`${formatDate(draft.effectiveFrom)} – ${formatDate(draft.effectiveTo)}`,
    draft.lines.length ? `Đơn giá: ${draft.lines.map((l) => l.unitPrice || '…').join(', ')}` : '',
    reason && `Lý do: ${reason}`].filter(Boolean).join(' · ');

const snapshot = (draft: PriceListDraft, reason: string) =>
  JSON.stringify([draft.effectiveFrom, draft.effectiveTo, draft.lines.map(({ key: _, ...line }) => line), reason.trim()]);

/** Chế độ chỉnh sửa bảng giá chưa được duyệt trên màn hình chi tiết. */
export function PriceListEditForm({ data, onCancel, onSaved, onReload }: Props) {
  const p = data.priceList;
  const isVersion = p.versionNo > 1;
  const initial = useMemo(() => toDraft(p), [p]);
  const [draft, setDraft] = useState<PriceListDraft>(initial);
  const stepsRef = useRef<HTMLDivElement>(null);
  useContractStepScroll(stepsRef);
  const [reason, setReason] = useState('');
  const [reasonError, setReasonError] = useState('');
  const [options, setOptions] = useState<PriceListOptions | null>(null);
  const [optionsError, setOptionsError] = useState<unknown>(null);
  const [review, setReview] = useState<ReviewerRound | null>(null);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [confirmLeave, setConfirmLeave] = useState(false);
  // Dòng giá lập trước đây còn gắn khu vực; giữ nguyên để sửa giá.
  const areaItems = p.lines.filter((l) => l.areaId).map((l) => ({
    itemId: '', serviceId: l.serviceId, serviceCode: l.unit, serviceName: l.serviceName, defaultUnit: l.unit,
    requiresArea: true, areaId: l.areaId, areaCode: null, areaName: l.areaName, areaActive: true,
  }));
  const dirty = snapshot(draft, reason) !== snapshot(initial, '');
  const formStore = useMemo(() => draftStore<EditDraftValues>(draftKeys.editPriceList(p.code), () => p.version), [p.code, p.version]);
  const autosave = useFormDraft({
    store: formStore,
    value: { draft, reason },
    dirty,
    enabled: !saving,
    onRestore: (restored) => { setDraft(restored.draft); setReason(restored.reason); },
    onReset: () => { setDraft(initial); setReason(''); setReasonError(''); setError(null); },
  });

  useEffect(() => {
    const controller = new AbortController();
    priceListsApi.options(p.contractCode, controller.signal)
      .then(setOptions)
      .catch((e) => { if (!controller.signal.aborted) setOptionsError(e); });
    return () => controller.abort();
  }, [p.contractCode]);

  useEffect(() => {
    if (p.status !== 'RevisionRequested' && p.status !== 'Rejected') return;
    const controller = new AbortController();
    documentRequest<{ rounds: ReviewerRound[] }>(`/price-lists/${encodeURIComponent(p.code)}/approval`, { signal: controller.signal })
      .then((progress) => setReview(progress.rounds.filter((r) => r.result === p.status).at(-1) ?? null))
      .catch(() => undefined);
    return () => controller.abort();
  }, [p.code, p.status]);

  const apiError = error instanceof ApiError ? error : null;
  const code = apiError?.code ?? '';
  const fields = priceListFieldErrors(error);
  const showNotices = code === 'PRICE_OVERLAP' || (code === 'VALIDATION' && Object.keys(fields).some((k) => k !== 'reason' && k !== 'lines'));
  const existing = code === 'PRICE_LIST_EXISTS' ? String(apiError?.details.priceListCode ?? '') : '';
  const badge = PRICE_LIST_STATUS_BADGE[p.status] ?? { label: p.status, tone: 'neutral' as const };
  const decisions = review?.steps.filter((s) => s.decision === 'RequestRevision' || s.decision === 'Reject') ?? [];

  async function save() {
    if (!reason.trim()) { setReasonError('Nhập lý do điều chỉnh.'); return; }
    setReasonError('');
    setSaving(true);
    setError(null);
    try {
      await autosave.flush();
      const result = await priceListsApi.update(p.code, p.version, draft, reason.trim());
      autosave.done();
      onSaved(result);
    } catch (e) {
      setError(e);
      setSaving(false);
    }
  }

  function cancel() {
    if (dirty) setConfirmLeave(true);
    else onCancel();
  }

  return (
    <div className="price-sections price-steps" ref={stepsRef}>
      <section className="price-card price-section">
        <div className="price-card__heading">
          <h2>Chỉnh sửa bảng giá {p.code}</h2>
          {code === 'PRICE_LIST_CHANGED' && <Button variant="ghost" className="btn--icon" aria-label="Tải lại bảng giá" title="Tải lại bảng giá" onClick={onReload}><Icon name="refresh" size={16} /></Button>}
        </div>
        <StatusBadge label={badge.label} tone={badge.tone} />
        <DraftBanner draft={autosave} disabled={saving} staleSummary={autosave.stale && draftSummary(autosave.stale.values)} />
        {decisions.length > 0 && review && (
          <Alert tone="warning" title={review.result === 'Rejected' ? 'Lý do từ chối của người duyệt' : 'Ý kiến yêu cầu chỉnh sửa của người duyệt'}>
            {decisions.map((s) => (
              <span key={s.id} className="price-notice__line">
                {s.name} · {s.assigneeName ?? '—'}{s.decidedAt ? ` · ${formatDateTime(s.decidedAt)}` : ''}: {s.comment || '(không ghi ý kiến)'}
              </span>
            ))}
            Người trình: {review.submittedByName} · {formatDateTime(review.submittedAt)}
          </Alert>
        )}
        {optionsError != null && <Alert tone="danger" title="Chưa tải được dịch vụ của hợp đồng">{priceListErrorMessage(optionsError)}</Alert>}
        {code === 'PRICE_LIST_CHANGED' && (
          <Alert tone="danger" title="Bảng giá vừa được thay đổi – chưa lưu">
            Bảng giá đã được cập nhật bởi thao tác khác. Hệ thống không ghi đè dữ liệu mới hơn; tải lại bảng giá rồi chỉnh sửa lại.
          </Alert>
        )}
        {code === 'NO_CHANGES' && <Alert tone="info" title="Không có nội dung cần cập nhật">Nội dung đang nhập giống nội dung đã lưu; không ghi lịch sử điều chỉnh.</Alert>}
        {existing && (
          <Alert tone="danger" title="Trùng đối tượng với bảng giá chưa được duyệt khác – chưa lưu"
            action={<Link to={ROUTES.priceListDetail(existing)}>Mở {existing}</Link>}>
            {existing} đang xử lý cho cùng dịch vụ của hợp đồng. Bỏ dịch vụ trùng ở mục 3 rồi lưu lại.
          </Alert>
        )}
        {code === 'USE_NEW_VERSION' && (
          <Alert tone="danger" title="Trùng thời gian với bảng giá đã duyệt – chưa lưu">
            {String(apiError?.details.priceListCode ?? '')} ({formatDate(String(apiError?.details.from ?? ''))} – {formatDate(String(apiError?.details.to ?? ''))}) đã có giá cho cùng phạm vi.
            Điều chỉnh thời gian hiệu lực ở mục 2 rồi lưu lại.
          </Alert>
        )}
        {fields.lines && <Alert tone="danger" title="Phạm vi áp dụng chưa hợp lệ – chưa lưu">{fields.lines}</Alert>}
        {(reasonError || fields.reason) && <Alert tone="danger" title="Thiếu lý do điều chỉnh – chưa lưu">Nhập lý do điều chỉnh ở cuối biểu mẫu rồi lưu lại.</Alert>}
        {showNotices && <PriceListNotices error={error} draft={draft} />}
        {error != null && !HANDLED.includes(code) && (
          <Alert tone="danger" title="Cập nhật bảng giá thất bại">{priceListErrorMessage(error)} Dữ liệu đã lưu trước đó được giữ nguyên.</Alert>
        )}
      </section>

      <ContractSection step={1} title="Khách hàng &amp; hợp đồng">
        <p className="price-section__hint">
          {isVersion
            ? 'Phạm vi áp dụng của phiên bản mới chỉ đọc. Để thêm hoặc bỏ dịch vụ, lập bảng giá mới.'
            : 'Thêm hoặc bỏ dịch vụ thuộc hợp đồng tại mục 3. Chi tiết bảng giá.'}
        </p>
        <dl className="price-read price-read--two">
          <div><dt>Mã khách hàng</dt><dd>{p.customerCode}</dd></div>
          <div><dt>Tên khách hàng</dt><dd>{p.customerName}</dd></div>
          <div><dt>Mã hợp đồng</dt><dd>{p.contractCode}</dd></div>
          <div><dt>Tên hợp đồng</dt><dd>{p.contractTitle}</dd></div>
        </dl>
      </ContractSection>

      <ContractSection step={2} title="Hiệu lực bảng giá">
        <p className="price-section__hint">
          {isVersion
            ? 'Ngày bắt đầu và kết thúc phải nằm trong khoảng cho phép theo căn cứ ngày của phiên bản.'
            : `Phải nằm trong thời hạn hợp đồng (${formatDate(p.contractStart)} – ${formatDate(p.contractEnd)}) và không trùng với bảng giá Đã duyệt/Đang áp dụng cùng đối tượng.`}
        </p>
        <div className="price-dates">
          <InputField type="date" label="Ngày bắt đầu" required value={draft.effectiveFrom} error={fields.effectiveFrom} disabled={saving}
            onChange={(e) => setDraft({ ...draft, effectiveFrom: e.target.value })} />
          <InputField type="date" label="Ngày kết thúc" required value={draft.effectiveTo} error={fields.effectiveTo} disabled={saving}
            onChange={(e) => setDraft({ ...draft, effectiveTo: e.target.value })} />
        </div>
      </ContractSection>

      <ContractSection step={3} title="Chi tiết bảng giá">
        <p className="price-section__hint">Mỗi loại dịch vụ có một đơn giá áp dụng tại mọi khu vực thực hiện.</p>
        {options
          ? <PriceLineTable items={[...options.items, ...areaItems]} lines={draft.lines} errors={fields} fixedScope={isVersion} onChange={(lines) => setDraft({ ...draft, lines })} />
          : !optionsError && <p role="status">Đang tải dịch vụ của hợp đồng…</p>}
      </ContractSection>

      <ContractSection step={4} title="Lý do điều chỉnh">
        <TextAreaField label="Lý do điều chỉnh" required maxLength={REASON_MAX} value={reason} disabled={saving}
          hint="Ghi rõ sai sót được khắc phục hoặc ý kiến người duyệt, khách hàng được cập nhật. Lý do được lưu cùng lịch sử điều chỉnh."
          error={reasonError || fields.reason}
          onChange={(e) => { setReason(e.target.value); setReasonError(''); }} />
      </ContractSection>

      <div className="price-form-actions">
        <DraftNote draft={autosave} />
        <Button variant="secondary" disabled={saving} onClick={cancel}>Hủy</Button>
        <Button disabled={saving || !options} onClick={() => void save()}>{saving ? 'Đang lưu…' : 'Lưu thay đổi'}</Button>
      </div>

      {confirmLeave && (
        <Dialog title="Rời biểu mẫu chỉnh sửa?" initialFocus="first" onClose={() => setConfirmLeave(false)}
          actions={<>
            <Button variant="secondary" onClick={() => setConfirmLeave(false)}>Tiếp tục chỉnh sửa</Button>
            <Button variant="danger" onClick={onCancel}>Rời biểu mẫu</Button>
          </>}>
          <p>Các thay đổi chưa lưu được giữ trong bản nháp của bạn; mở lại Chỉnh sửa để tiếp tục. Bảng giá giữ nguyên nội dung đã lưu.</p>
        </Dialog>
      )}
    </div>
  );
}
