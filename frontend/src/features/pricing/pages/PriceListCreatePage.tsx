import { useEffect, useMemo, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { InputField } from '@/components/form/InputField';
import { SelectField } from '@/components/form/SelectField';
import { ROUTES } from '@/constants/routes';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { contractsApi } from '@/features/contracts/api/contractsApi';
import type { ContractListItem } from '@/features/contracts/types/contract';
import { CONTRACT_STATUS_BADGE } from '@/features/contracts/utils/contractStatus';
import { formatDate } from '@/utils/format';
import { priceListsApi } from '../api/priceListsApi';
import { ContractInfoCard } from '../components/ContractInfoCard';
import { ExistingPriceLists } from '../components/ExistingPriceLists';
import { usePriceListAutosave } from '../hooks/usePriceListAutosave';
import { OptionPicker } from '../components/OptionPicker';
import { newLine, PriceLineTable } from '../components/PriceLineTable';
import { PriceListNotices } from '../components/PriceListNotices';
import { PriceListSidePanels } from '../components/PriceListSidePanels';
import { PriceVersionDialog } from '../components/PriceVersionDialog';
import type { IncompletePriceListDraft, PriceListDraft, PriceListOptions } from '../types/priceList';
import { EMPTY_PRICE_LIST_DRAFT, overlapRange, priceConflicts, priceListErrorMessage, priceListFieldErrors } from '../utils/priceListPresentation';
import './PriceList.css';

type Options = { kind: 'idle' } | { kind: 'loading' } | { kind: 'ok'; data: PriceListOptions } | { kind: 'error'; error: unknown };
type ScopeMode = 'group' | 'service';

/** SYS-PRC-01 · Lập bảng giá dự thảo (Figma page 06 Bảng giá, frame 01.1–01.11). */
export function PriceListCreatePage() {
  const { user } = useAuth();
  const navigate = useNavigate();
  const [contracts, setContracts] = useState<ContractListItem[]>([]);
  const [customerCode, setCustomerCode] = useState('');
  const [contractCode, setContractCode] = useState('');
  const [options, setOptions] = useState<Options>({ kind: 'idle' });
  const [scopeMode, setScopeMode] = useState<ScopeMode>('group');
  const [scopeValue, setScopeValue] = useState('');
  const [scopeError, setScopeError] = useState(false);
  const [draft, setDraft] = useState<PriceListDraft>(EMPTY_PRICE_LIST_DRAFT);
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState<unknown>(null);
  const [loadError, setLoadError] = useState<unknown>(null);
  const [versionOpen, setVersionOpen] = useState(false);
  const [restoredAt, setRestoredAt] = useState<Date | null>(null);
  const pendingRestore = useRef<IncompletePriceListDraft | null>(null);

  useEffect(() => {
    const loaded = Promise.all((['active', 'signed'] as const).map((status) =>
      contractsApi.list({ query: { documentType: 'contract', keyword: '', status, areaCode: '', contractType: '', page: 1, size: 100 }, variant: 'all' })))
      .then((results) => results.flatMap((result) => result.items));
    loaded.then(setContracts).catch(setLoadError);
    // A draft is restored only when its contract is still selectable.
    Promise.all([loaded, priceListsApi.incompleteDraft()]).then(([items, saved]) => {
      if (!saved || !items.some((c) => c.code === saved.contractCode)) return;
      pendingRestore.current = saved;
      setCustomerCode(saved.customerCode);
      setContractCode(saved.contractCode);
    }).catch(() => undefined);
  }, []);

  const customers = useMemo(
    () => [...new Map(contracts.map((c) => [c.customerCode, c.customerName])).entries()].map(([value, name]) => ({ value, label: `${value} · ${name}` })),
    [contracts],
  );
  const ofCustomer = contracts.filter((c) => c.customerCode === customerCode);
  const selectedContract = contracts.find((c) => c.code === contractCode);
  const badgeOf = (c: ContractListItem) => CONTRACT_STATUS_BADGE[c.status] ?? { label: c.status, tone: 'neutral' as const };

  useEffect(() => {
    setSaveError(null); setScopeError(false);
    if (!pendingRestore.current) { setScopeValue(''); setScopeMode('group'); setDraft(EMPTY_PRICE_LIST_DRAFT); }
    if (!contractCode) return setOptions({ kind: 'idle' });
    const controller = new AbortController();
    setOptions({ kind: 'loading' });
    priceListsApi.options(contractCode, controller.signal)
      .then((data) => setOptions({ kind: 'ok', data }))
      .catch((error) => { if (!controller.signal.aborted) setOptions({ kind: 'error', error }); });
    return () => controller.abort();
  }, [contractCode]);

  const ready = options.kind === 'ok' ? options.data : null;
  const autosave = usePriceListAutosave({ contractCode, scopeValue, draft, enabled: ready != null && !saving && pendingRestore.current == null });

  useEffect(() => {
    const saved = pendingRestore.current;
    if (!saved || !ready || ready.contract.code !== saved.contractCode) return;
    pendingRestore.current = null;
    const picked = new Set(saved.lines.map((line) => line.serviceId));
    const wholeContract = picked.size === new Set(ready.items.map((item) => item.serviceId)).size;
    const single = !wholeContract && picked.size === 1;
    setScopeMode(single ? 'service' : 'group');
    setScopeValue(picked.size === 0 ? '' : single ? [...picked][0] : 'all');
    setDraft({
      effectiveFrom: saved.effectiveFrom ?? '',
      effectiveTo: saved.effectiveTo ?? '',
      lines: saved.lines.map((line) => ({
        ...newLine(ready.items.find((item) => item.serviceId === line.serviceId && (item.areaId ?? null) === line.areaId), ready.units),
        unit: line.unit ?? '',
        unitPrice: line.unitPrice == null ? '' : String(line.unitPrice),
        taxRate: String(line.taxRate),
      })),
    });
    const at = saved.savedAt ? new Date(saved.savedAt) : null;
    autosave.adopt(saved.code, saved.version, saved.contractCode, at);
    setRestoredAt(at ?? new Date());
  }, [ready, autosave]);
  const fieldErrors = priceListFieldErrors(saveError);
  const conflicts = priceConflicts(saveError);
  const apiError = saveError instanceof ApiError ? saveError : null;
  const existing = apiError?.code === 'PRICE_LIST_EXISTS' ? String(apiError.details.priceListCode ?? '') : '';
  const services = ready ? [...new Map(ready.items.map((i) => [i.serviceId, i])).values()] : [];

  function chooseScope(mode: ScopeMode, value: string) {
    if (!ready) return;
    setScopeMode(mode); setScopeValue(value); setScopeError(false); setSaveError(null);
    const picked = value === '' ? [] : mode === 'group' ? ready.items : ready.items.filter((i) => i.serviceId === value);
    setDraft((d) => ({ ...d, lines: picked.map((item) => newLine(item, ready.units)) }));
  }

  async function save() {
    if (!ready) return;
    if (!scopeValue) { setScopeError(true); return; }
    setSaving(true);
    setSaveError(null);
    try {
      const saved = await autosave.flush();
      const code = saved
        ? (await priceListsApi.complete(saved.code, saved.version, draft), saved.code)
        : (await priceListsApi.create(ready.contract.code, draft)).code;
      navigate(`/bang-gia/${encodeURIComponent(code)}`, { state: { created: true } });
    } catch (error) {
      setSaveError(error);
      if (error instanceof ApiError && error.code === 'USE_NEW_VERSION') setVersionOpen(true);
      setSaving(false);
    }
  }

  async function discardDraft() {
    await autosave.discard();
    setRestoredAt(null); setCustomerCode(''); setContractCode(''); setScopeValue(''); setScopeMode('group'); setDraft(EMPTY_PRICE_LIST_DRAFT);
  }

  const contractError = options.kind === 'error' && options.error instanceof ApiError && options.error.code === 'CONTRACT_STATUS' && selectedContract
    ? `Hợp đồng đang ${badgeOf(selectedContract).label}, chưa lập bảng giá. Chọn hợp đồng Đã ký hoặc Có hiệu lực.`
    : undefined;
  const dateConflictNote = conflicts[0]
    ? `${conflicts[0].service} trùng ${overlapRange(conflicts[0], draft.effectiveFrom, draft.effectiveTo).map(formatDate).join(' – ')} với ${conflicts[0].priceListCode}.`
    : undefined;

  return (
    <>
      <nav className="breadcrumb" aria-label="Đường dẫn">
        <span>Bảng giá</span><span className="breadcrumb__separator">/</span>
        <span className="breadcrumb__current" aria-current="page">Lập bảng giá</span>
      </nav>
      <div className="page-header">
        <div className="page-header__title">
          <h1>Lập bảng giá</h1>
          <p>Trường có dấu * là bắt buộc. Bảng giá được lưu ở trạng thái Dự thảo, chưa gửi khách hàng xác nhận.</p>
        </div>
        <div className="page-header__actions">
          {autosave.status !== 'idle' && (
            <span className="autosave-note" role="status">
              {autosave.status === 'saving' && 'Đang lưu nháp…'}
              {autosave.status === 'saved' && autosave.savedAt && `Đã lưu nháp lúc ${autosave.savedAt.toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' })}`}
              {autosave.status === 'error' && 'Chưa lưu được nháp'}
              {autosave.status === 'blocked' && 'Chưa lưu nháp: đã có bảng giá chưa duyệt cùng đối tượng'}
            </span>
          )}
          <Button variant="secondary" disabled={saving} onClick={() => void autosave.discard().then(() => navigate(ROUTES.dashboard))}>Hủy</Button>
          {existing
            ? <ButtonLink to={ROUTES.priceListDetail(existing)}>Mở bảng giá {existing}</ButtonLink>
            : <Button disabled={!ready || saving} onClick={save}>{saving ? 'Đang lưu…' : 'Lưu dự thảo'}</Button>}
        </div>
      </div>

      <div className="price-layout">
        <div className="price-main">
          {loadError != null && <Alert tone="danger" title="Chưa tải được danh sách hợp đồng">{priceListErrorMessage(loadError)}</Alert>}
          {options.kind === 'error' && (
            <Alert tone="danger" title="Không thể lập bảng giá cho hợp đồng đã chọn">
              {contractError && selectedContract
                ? `${selectedContract.code} đang ở trạng thái ${badgeOf(selectedContract).label}. Chỉ lập bảng giá khi khách hàng không bị tạm ngưng và hợp đồng Đã ký hoặc Có hiệu lực. Chọn lại khách hàng, hợp đồng hoặc hủy thao tác.`
                : priceListErrorMessage(options.error)}
            </Alert>
          )}
          {restoredAt && (
            <Alert tone="info" title={`Đã khôi phục bản nháp lưu lúc ${restoredAt.toLocaleString('vi-VN')}`}
              action={<button type="button" className="autosave-link" onClick={() => void discardDraft()}>Bỏ bản nháp</button>}>
              Các thông tin bạn đã nhập được giữ lại; tiếp tục nhập hoặc bỏ bản nháp để lập mới.
            </Alert>
          )}
          <PriceListNotices error={saveError} scopeError={scopeError} draft={draft} />

          <div className="price-card price-sections">
            <section className="price-section">
              <h2>1. Khách hàng &amp; hợp đồng</h2>
              <p className="price-section__hint">Chọn khách hàng và hợp đồng liên quan. Chỉ lập được bảng giá khi khách hàng không bị tạm ngưng và hợp đồng ở trạng thái Đã ký hoặc Có hiệu lực.</p>
              <OptionPicker label="Khách hàng" required placeholder="Chọn khách hàng" searchPlaceholder="Tìm theo mã hoặc tên khách hàng"
                options={customers} value={customerCode} onChange={(value) => { setCustomerCode(value); setContractCode(''); }} />
              <OptionPicker label="Hợp đồng" required placeholder="Chọn hợp đồng của khách hàng" searchPlaceholder="Tìm theo mã hoặc tên hợp đồng"
                disabled={!customerCode} value={contractCode} onChange={setContractCode} error={contractError}
                options={ofCustomer.map((c) => ({ value: c.code, label: `${c.code} · ${c.title}`, sub: `Hiệu lực ${formatDate(c.effectiveFrom)} – ${formatDate(c.effectiveTo)}`, badge: badgeOf(c) }))}
                footer={customerCode ? `${ofCustomer.length} hợp đồng Đã ký hoặc Có hiệu lực của ${customerCode}` : undefined} />
              {options.kind === 'loading' && <p role="status">Đang tải thông tin hợp đồng…</p>}
              {ready && <ContractInfoCard code={ready.contract.code} startDate={ready.contract.startDate} endDate={ready.contract.endDate} items={ready.items} />}
            </section>

            {ready && (
              <>
                <section className="price-section">
                  <h2>2. Phạm vi áp dụng</h2>
                  <p className="price-section__hint">Phạm vi gồm khách hàng, hợp đồng và nhóm dịch vụ hoặc loại dịch vụ. Hệ thống dùng phạm vi này để rà soát các bảng giá cùng đối tượng.</p>
                  <div className="scope-cards" role="radiogroup" aria-label="Cách xác định phạm vi">
                    <label className={scopeMode === 'group' ? 'scope-card scope-card--on' : 'scope-card'}>
                      <input type="radio" name="scope" checked={scopeMode === 'group'} onChange={() => chooseScope('group', '')} />
                      <span><strong>Theo nhóm dịch vụ</strong><small>Áp dụng cho các loại dịch vụ thuộc nhóm có trong hợp đồng.</small></span>
                    </label>
                    <label className={scopeMode === 'service' ? 'scope-card scope-card--on' : 'scope-card'}>
                      <input type="radio" name="scope" checked={scopeMode === 'service'} onChange={() => chooseScope('service', '')} />
                      <span><strong>Theo loại dịch vụ</strong><small>Chọn từng loại dịch vụ cụ thể thuộc hợp đồng.</small></span>
                    </label>
                  </div>
                  {scopeMode === 'group' ? (
                    <SelectField label="Nhóm dịch vụ" required placeholder="Chọn nhóm dịch vụ" value={scopeValue} onChange={(v) => chooseScope('group', v)}
                      error={scopeError ? 'Chưa chọn nhóm dịch vụ – phạm vi áp dụng chưa rõ.' : undefined}
                      options={[{ value: 'all', label: `Dịch vụ thuộc hợp đồng · ${services.length} loại dịch vụ (${services.map((s) => s.serviceCode).join(', ')})` }]} />
                  ) : (
                    <SelectField label="Loại dịch vụ" required placeholder="Chọn loại dịch vụ" value={scopeValue} onChange={(v) => chooseScope('service', v)}
                      error={scopeError ? 'Chưa chọn loại dịch vụ – phạm vi áp dụng chưa rõ.' : undefined}
                      options={services.map((s) => ({ value: s.serviceId, label: `${s.serviceCode} ${s.serviceName}` }))} />
                  )}
                  <ExistingPriceLists lists={ready.existingPriceLists}
                    highlight={conflicts.length ? { codes: conflicts.map((c) => c.priceListCode), tone: 'danger' } : existing ? { codes: [existing], tone: 'warning' } : undefined} />
                </section>

                <section className="price-section">
                  <h2>3. Thời gian hiệu lực</h2>
                  <p className="price-section__hint">
                    Phải nằm trong thời hạn hợp đồng ({formatDate(ready.contract.startDate)} – {formatDate(ready.contract.endDate)}), ngày bắt đầu không sau ngày kết thúc và không trùng với bảng giá Đã duyệt/Đang áp dụng cùng đối tượng.
                  </p>
                  <div className="price-dates">
                    <InputField type="date" label="Hiệu lực từ ngày" required value={draft.effectiveFrom} error={fieldErrors.effectiveFrom ?? dateConflictNote}
                      onChange={(e) => setDraft({ ...draft, effectiveFrom: e.target.value })} />
                    <InputField type="date" label="Hiệu lực đến ngày" required value={draft.effectiveTo} error={fieldErrors.effectiveTo}
                      onChange={(e) => setDraft({ ...draft, effectiveTo: e.target.value })} />
                  </div>
                </section>

                <section className="price-section">
                  <h2>4. Dòng giá</h2>
                  <p className="price-section__hint">Mỗi loại dịch vụ chỉ có một đơn giá. Dịch vụ gắn mặt bằng bắt buộc chọn khu vực thực hiện đang Hoạt động, thuộc khu vực thực hiện của hợp đồng.</p>
                  <PriceLineTable items={ready.items} units={ready.units} lines={draft.lines} errors={fieldErrors} onChange={(lines) => setDraft({ ...draft, lines })} />
                </section>

                {existing && (
                  <section className="price-section">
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
        <PriceListSidePanels owner={user?.fullName ?? ''} />
      </div>

      {versionOpen && apiError?.code === 'USE_NEW_VERSION' && ready && (
        <PriceVersionDialog error={apiError} draft={draft} contractCode={ready.contract.code} customerCode={ready.contract.customerCode} onClose={() => setVersionOpen(false)} />
      )}
    </>
  );
}
