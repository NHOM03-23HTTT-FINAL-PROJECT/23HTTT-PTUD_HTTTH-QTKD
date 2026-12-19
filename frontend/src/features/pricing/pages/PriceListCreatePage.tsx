import { ContractSection } from '@/features/contracts/components/ContractFormParts';
import { useContractStepScroll } from '@/features/contracts/hooks/useContractStepScroll';
import '@/features/contracts/pages/Contracts.css';
import { useEffect, useMemo, useRef, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { DraftBanner, DraftNote } from '@/components/draft/DraftStatus';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { InputField } from '@/components/form/InputField';
import { ROUTES } from '@/constants/routes';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { contractsApi } from '@/features/contracts/api/contractsApi';
import type { ContractListItem } from '@/features/contracts/types/contract';
import { CONTRACT_STATUS_BADGE } from '@/features/contracts/utils/contractStatus';
import { useFormDraft } from '@/hooks/useFormDraft';
import { draftKeys, draftStore } from '@/lib/drafts/draftStore';
import { formatDate } from '@/utils/format';
import { priceListsApi } from '../api/priceListsApi';
import { ContractInfoCard } from '../components/ContractInfoCard';
import { ExistingPriceLists } from '../components/ExistingPriceLists';
import { OptionPicker } from '../components/OptionPicker';
import { newLine, PriceLineTable } from '../components/PriceLineTable';
import { PriceListNotices } from '../components/PriceListNotices';
import { PriceListSidePanels } from '../components/PriceListSidePanels';
import { PriceVersionDialog } from '../components/PriceVersionDialog';
import type { PriceListDraft, PriceListOptions } from '../types/priceList';
import { EMPTY_PRICE_LIST_DRAFT, overlapRange, priceConflicts, priceListErrorMessage, priceListFieldErrors } from '../utils/priceListPresentation';
import './PriceList.css';

type Options = { kind: 'idle' } | { kind: 'loading' } | { kind: 'ok'; data: PriceListOptions } | { kind: 'error'; error: unknown };
/** Những gì đang nhập trên biểu mẫu lập bảng giá, giữ làm bản nháp. */
type PriceListDraftValues = { customerCode: string; contractCode: string; draft: PriceListDraft };

const loadContracts = (keyword = '') => Promise.all((['draft', 'revision-requested', 'approved', 'signed', 'active'] as const).map((status) =>
  contractsApi.list({ query: { documentType: 'contract', keyword, status, areaCode: '', contractType: '', page: 1, size: 100 }, variant: 'all' })))
  .then((results) => results.flatMap((result) => result.items));

/** SYS-PRC-01 · Lập bảng giá dự thảo (Figma page 06 Bảng giá, frame 01.1–01.11). */
type EmbeddedPriceForm = { code: string; onClose: () => void; onCreated: (code: string) => void };

export function PriceListCreatePage({ embedded }: { embedded?: EmbeddedPriceForm } = {}) {
  const { user } = useAuth();
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const target = params.get('contract') ?? '';
  const [contracts, setContracts] = useState<ContractListItem[]>([]);
  const [customerCode, setCustomerCode] = useState('');
  const [contractCode, setContractCode] = useState(embedded?.code ?? '');
  const [options, setOptions] = useState<Options>({ kind: 'idle' });
  const [draft, setDraft] = useState<PriceListDraft>(EMPTY_PRICE_LIST_DRAFT);
  const [saving, setSaving] = useState(false);
  const saveInFlight = useRef(false);
  const stepsRef = useRef<HTMLDivElement>(null);
  useContractStepScroll(stepsRef);
  const [saveError, setSaveError] = useState<unknown>(null);
  const [loadError, setLoadError] = useState<unknown>(null);
  const [versionOpen, setVersionOpen] = useState(false);
  const pendingRestore = useRef<PriceListDraftValues | null>(null);
  const [restoreVersion, setRestoreVersion] = useState(0);
  const restoredContract = useRef(false);
  const [contractsLoad] = useState(() => embedded ? Promise.resolve([]) : target
    ? Promise.all([loadContracts(), loadContracts(target)]).then(([all, matches]) =>
      [...new Map([...all, ...matches].map(item => [item.code, item])).values()])
    : loadContracts());
  // A draft is restored only when its contract is still selectable.
  const [formStore] = useState(() => {
    const store = draftStore<PriceListDraftValues>(draftKeys.newPriceList);
    return {
      ...store,
      load: async () => {
        const [items, saved] = await Promise.all([contractsLoad, store.load()]);
        return saved && items.some((c) => c.code === saved.values.contractCode) ? saved : null;
      },
    };
  });

  useEffect(() => {
    let active = true;
    contractsLoad.then(items => {
      if (!active) return;
      setContracts(items);
      const selected = items.find(item => item.code === target);
      if (selected && !restoredContract.current) {
        setCustomerCode(selected.customerCode);
        setContractCode(selected.code);
      }
    }).catch(error => { if (active) setLoadError(error); });
    return () => { active = false; };
  }, [contractsLoad, target]);

  const customers = useMemo(
    () => [...new Map(contracts.map((c) => [c.customerCode, c.customerName])).entries()].map(([value, name]) => ({ value, label: `${value} · ${name}` })),
    [contracts],
  );
  const ofCustomer = contracts.filter((c) => c.customerCode === customerCode);
  const selectedContract = contracts.find((c) => c.code === contractCode);
  const badgeOf = (c: ContractListItem) => CONTRACT_STATUS_BADGE[c.status] ?? { label: c.status, tone: 'neutral' as const };

  useEffect(() => {
    setSaveError(null);
    if (!pendingRestore.current) setDraft(EMPTY_PRICE_LIST_DRAFT);
    if (!contractCode) return setOptions({ kind: 'idle' });
    const controller = new AbortController();
    setOptions({ kind: 'loading' });
    priceListsApi.options(contractCode, controller.signal)
      .then((data) => setOptions({ kind: 'ok', data }))
      .catch((error) => { if (!controller.signal.aborted) setOptions({ kind: 'error', error }); });
    return () => controller.abort();
  }, [contractCode]);

  const ready = options.kind === 'ok' ? options.data : null;
  const autosave = useFormDraft({
    store: embedded ? null : formStore,
    value: { customerCode, contractCode, draft },
    dirty: contractCode !== '' && (draft.effectiveFrom !== '' || draft.effectiveTo !== '' || draft.lines.some(line =>
      line.unitPrice !== '' || line.taxRate !== '8')),
    enabled: ready != null && !saving && pendingRestore.current == null,
    onRestore: (saved) => {
      restoredContract.current = true;
      pendingRestore.current = saved;
      setRestoreVersion(value => value + 1);
      setCustomerCode(saved.customerCode);
      setContractCode(saved.contractCode);
    },
    onReset: () => { setCustomerCode(''); setContractCode(''); setDraft(EMPTY_PRICE_LIST_DRAFT); },
  });

  useEffect(() => {
    const saved = pendingRestore.current;
    if (!ready || ready.contract.code !== contractCode) return;
    const restored = saved?.contractCode === contractCode ? saved.draft : EMPTY_PRICE_LIST_DRAFT;
    pendingRestore.current = null;
    const lines = ready.items.map(item => {
      const line = restored.lines.find(saved => saved.serviceId === item.serviceId);
      return line ? { ...line, areaId: '' } : newLine(item);
    });
    setDraft({ ...restored, lines });
  }, [ready, contractCode, restoreVersion]);
  const fieldErrors = priceListFieldErrors(saveError);
  const conflicts = priceConflicts(saveError);
  const apiError = saveError instanceof ApiError ? saveError : null;
  const existing = apiError?.code === 'PRICE_LIST_EXISTS' ? String(apiError.details.priceListCode ?? '') : '';

  async function save() {
    if (!ready || saveInFlight.current) return;
    if (!draft.lines.length) return;
    saveInFlight.current = true;
    setSaving(true);
    setSaveError(null);
    try {
      await autosave.flush();
      const { code } = await priceListsApi.create(ready.contract.code, draft, { preserveFormDraft: !!embedded });
      autosave.done();
      if (embedded) embedded.onCreated(code);
      else navigate(ROUTES.priceListDetail(code), { state: { created: true } });
    } catch (error) {
      setSaveError(error);
      if (error instanceof ApiError && error.code === 'USE_NEW_VERSION') setVersionOpen(true);
      setSaving(false);
    } finally {
      saveInFlight.current = false;
    }
  }

  const contractError = options.kind === 'error' && options.error instanceof ApiError && options.error.code === 'CONTRACT_STATUS' && selectedContract
    ? `Hợp đồng đang ${badgeOf(selectedContract).label}, chưa lập được bảng giá. Chọn hợp đồng Nháp, Đã duyệt, Đã ký hoặc Có hiệu lực.`
    : undefined;
  const dateConflictNote = conflicts[0]
    ? `${conflicts[0].service} trùng ${overlapRange(conflicts[0], draft.effectiveFrom, draft.effectiveTo).map(formatDate).join(' – ')} với ${conflicts[0].priceListCode}.`
    : undefined;

  const actions = <>
    {!embedded && <DraftNote draft={autosave} />}
    <Button variant="secondary" disabled={saving} onClick={() => {
      if (embedded) embedded.onClose();
      else void autosave.discard().then(() => navigate(target ? ROUTES.contractDetail(target) : ROUTES.priceLists));
    }}>Hủy</Button>
    {existing
      ? <ButtonLink to={ROUTES.priceListDetail(existing)}>Mở bảng giá {existing}</ButtonLink>
      : <Button disabled={!ready || !draft.lines.length || saving} onClick={save}>{saving ? 'Đang lưu…' : 'Lưu dự thảo'}</Button>}
  </>;
  const fields = <>
      {!embedded && <DraftBanner draft={autosave} disabled={saving} />}
      <div className={embedded ? 'price-layout price-layout--embedded' : 'price-layout'}>
        <div className="price-main">
          {loadError != null && <Alert tone="danger" title="Chưa tải được danh sách hợp đồng">{priceListErrorMessage(loadError)}</Alert>}
          {options.kind === 'error' && (
            <Alert tone="danger" title="Không thể lập bảng giá cho hợp đồng đã chọn">
              {contractError && selectedContract
                ? `${selectedContract.code} đang ở trạng thái ${badgeOf(selectedContract).label}. Chỉ lập bảng giá khi khách hàng không bị tạm ngưng và hợp đồng Đã ký hoặc Có hiệu lực. Chọn lại khách hàng, hợp đồng hoặc hủy thao tác.`
                : priceListErrorMessage(options.error)}
            </Alert>
          )}
          <PriceListNotices error={saveError} draft={draft} />

          <div className="price-sections price-steps" ref={stepsRef}>
            <ContractSection step={1} title="Khách hàng &amp; hợp đồng">
              {embedded ? <dl className="price-read price-read--two">
                <div><dt>Mã hợp đồng</dt><dd>{embedded.code}</dd></div>
                {ready && <><div><dt>Tên hợp đồng</dt><dd>{ready.contract.title}</dd></div>
                  <div><dt>Mã khách hàng</dt><dd>{ready.contract.customerCode}</dd></div>
                  <div><dt>Tên khách hàng</dt><dd>{ready.contract.customerName}</dd></div></>}
              </dl> : <>

              <OptionPicker label="Khách hàng" required placeholder="Chọn khách hàng" searchPlaceholder="Tìm theo mã hoặc tên khách hàng"
                options={customers} value={customerCode} onChange={(value) => { setCustomerCode(value); setContractCode(''); }} />
              <OptionPicker label="Hợp đồng" required placeholder="Chọn hợp đồng của khách hàng" searchPlaceholder="Tìm theo mã hoặc tên hợp đồng"
                disabled={!customerCode} value={contractCode} onChange={setContractCode} error={contractError}
                options={ofCustomer.map((c) => ({ value: c.code, label: `${c.code} · ${c.title}`, sub: `Hiệu lực ${formatDate(c.effectiveFrom)} – ${formatDate(c.effectiveTo)}`, badge: badgeOf(c) }))}
                footer={customerCode ? `${ofCustomer.length} hợp đồng của ${customerCode}` : undefined} />
              </>}
              {options.kind === 'loading' && <p role="status">Đang tải thông tin hợp đồng…</p>}
              {ready && <ContractInfoCard startDate={ready.contract.startDate} endDate={ready.contract.endDate} />}
            </ContractSection>

            {ready && (
              <>
                <ContractSection step={2} title="Hiệu lực bảng giá">
                  <p className="price-section__hint">
                    Chọn ngày trong thời hạn hợp đồng và tránh trùng kỳ giá đã duyệt cùng phạm vi.
                  </p>
                  <div className="price-dates">
                    <InputField type="date" label="Ngày bắt đầu" required value={draft.effectiveFrom} error={fieldErrors.effectiveFrom ?? dateConflictNote}
                      onChange={(e) => setDraft({ ...draft, effectiveFrom: e.target.value })} />
                    <InputField type="date" label="Ngày kết thúc" required value={draft.effectiveTo} error={fieldErrors.effectiveTo}
                      onChange={(e) => setDraft({ ...draft, effectiveTo: e.target.value })} />
                  </div>
                </ContractSection>

                <ContractSection step={3} title="Chi tiết bảng giá">
                  <p className="price-section__hint">Dịch vụ được lấy tự động từ hợp đồng; mỗi dịch vụ có một đơn giá áp dụng tại mọi khu vực thực hiện.</p>
                  <PriceLineTable fixedScope items={ready.items} lines={draft.lines} errors={fieldErrors} onChange={(lines) => setDraft({ ...draft, lines })} />
                  <ExistingPriceLists lists={ready.existingPriceLists}
                    highlight={conflicts.length ? { codes: conflicts.map((c) => c.priceListCode), tone: 'danger' } : existing ? { codes: [existing], tone: 'warning' } : undefined} />
                </ContractSection>

                {existing && (
                  <section className="price-card price-section">
                    <Alert tone="warning" title="Đã có bảng giá chưa được duyệt cùng đối tượng"
                      action={<a href={ROUTES.priceListDetail(existing)} onClick={(e) => { e.preventDefault(); navigate(ROUTES.priceListDetail(existing)); }}>Mở {existing}</a>}>
                      {existing} đang {String(apiError?.details.status === 'Draft' ? 'ở trạng thái Dự thảo' : 'chưa được duyệt')} cho cùng khách hàng, hợp đồng và phạm vi. Hệ thống không tạo bảng giá mới – mở {existing} để tiếp tục xử lý theo trạng thái hiện tại.
                    </Alert>
                  </section>
                )}
              </>
            )}
          </div>
        </div>
        {!embedded && <PriceListSidePanels owner={user?.fullName ?? ''} />}
      </div>
    </>;

  return <>
    {embedded ? (
      <Dialog title="Thêm bảng giá" role="dialog" className="price-create-dialog" width={1040}
        onClose={() => { if (!saving && !versionOpen) embedded.onClose(); }} actions={actions}>
        {fields}
      </Dialog>
    ) : <>
      <nav className="breadcrumb" aria-label="Đường dẫn">
        <span>Bảng giá</span><span className="breadcrumb__separator">/</span>
        <span className="breadcrumb__current" aria-current="page">Lập bảng giá</span>
      </nav>
      <div className="page-header">
        <div className="page-header__title">
          <h1>Lập bảng giá</h1>
          <p>Lưu dự thảo để gửi khách hàng xác nhận sau.</p>
        </div>
      </div>
      {fields}
      <div className="price-form-actions">{actions}</div>
    </>}
      {versionOpen && apiError?.code === 'USE_NEW_VERSION' && ready && (
        <PriceVersionDialog error={apiError} draft={draft} contractCode={ready.contract.code} customerCode={ready.contract.customerCode} onClose={() => setVersionOpen(false)} />
      )}
    </>;
}
