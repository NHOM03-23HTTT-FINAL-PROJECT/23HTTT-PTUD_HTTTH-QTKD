import { useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { DateInput } from '@/components/form/DateInput';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { ROUTES } from '@/constants/routes';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { outputsApi } from '../api/outputsApi';
import type { OutputOptions, PeriodDetail, PreparedPeriod } from '../types/output';
import { outputError } from '../utils/outputErrors';
import { formatPeriod } from '../utils/outputFormat';
import { canSubmitLockRequest } from '../utils/outputPreparation';
import { Notice } from './OutputLayout';
import { PeriodChecksSummary } from './PeriodChecksSummary';
import { SearchableChoiceField } from './SearchableChoiceField';

type Props = {
  open: boolean;
  initialContractId?: string;
  initialBillingPeriod?: string;
  onClose: () => void;
  onSubmitted: (period: PreparedPeriod | PeriodDetail['period']) => void;
  onRefreshList: () => void;
};

export function RequestLockDialog({ open, initialContractId = '', initialBillingPeriod = '', onClose, onSubmitted, onRefreshList }: Props) {
  const { user } = useAuth();
  const [options, setOptions] = useState<OutputOptions>();
  const [optionsLoading, setOptionsLoading] = useState(false);
  const [optionsError, setOptionsError] = useState('');
  const [customerId, setCustomerId] = useState('');
  const [contractId, setContractId] = useState(initialContractId);
  const [periods, setPeriods] = useState<PreparedPeriod[]>([]);
  const [periodsLoading, setPeriodsLoading] = useState(false);
  const [periodsError, setPeriodsError] = useState('');
  const [billingPeriod, setBillingPeriod] = useState(initialBillingPeriod);
  const [detail, setDetail] = useState<PeriodDetail>();
  const [detailLoading, setDetailLoading] = useState(false);
  const [detailError, setDetailError] = useState('');
  const [busy, setBusy] = useState(false);
  const [submitError, setSubmitError] = useState('');
  const [reloadFailed, setReloadFailed] = useState(false);
  const [reloadTick, setReloadTick] = useState(0);

  useEffect(() => {
    if (!open) return;
    let active = true;
    setCustomerId(initialContractId ? options?.contracts.find(c => c.id === initialContractId)?.customerId ?? '' : '');
    setContractId(initialContractId);
    setPeriods([]);
    setPeriodsError('');
    setBillingPeriod(initialBillingPeriod);
    setDetail(undefined);
    setDetailError('');
    setSubmitError('');
    setReloadFailed(false);
    setOptionsLoading(true);
    setOptionsError('');
    outputsApi.options()
      .then(res => {
        if (!active) return;
        setOptions(res);
        if (initialContractId) {
          setCustomerId(res.contracts.find(c => c.id === initialContractId)?.customerId ?? '');
        }
      })
      .catch(err => { if (active) setOptionsError(outputError(err)); })
      .finally(() => { if (active) setOptionsLoading(false); });
    return () => { active = false; };
  }, [open, initialContractId, initialBillingPeriod]);

  useEffect(() => {
    if (!open || !contractId) {
      setPeriods([]);
      setPeriodsError('');
      return;
    }
    const controller = new AbortController();
    setPeriods([]);
    setPeriodsLoading(true);
    setPeriodsError('');
    outputsApi.contractPeriods(contractId, controller.signal)
      .then(list => {
        if (controller.signal.aborted) return;
        setPeriods(list);
        const firstDraft = list.find(p => p.status === 'Draft');
        setBillingPeriod(current => current || firstDraft?.billingPeriod || '');
      })
      .catch(err => {
        if (!controller.signal.aborted) setPeriodsError(outputError(err));
      })
      .finally(() => {
        if (!controller.signal.aborted) setPeriodsLoading(false);
      });
    return () => controller.abort();
  }, [open, contractId, reloadTick]);

  const matchedPeriod = useMemo(
    () => periods.find(p => p.contractId === contractId && p.billingPeriod === billingPeriod),
    [periods, contractId, billingPeriod],
  );

  useEffect(() => {
    setDetail(undefined);
    setDetailError('');
    if (!open || !matchedPeriod || matchedPeriod.status !== 'Draft') {
      setDetailLoading(false);
      return;
    }
    let active = true;
    setDetailLoading(true);
    outputsApi.period(matchedPeriod.id)
      .then(res => { if (active) setDetail(res); })
      .catch(err => {
        if (active) {
          setDetail(undefined);
          setDetailError(outputError(err));
        }
      })
      .finally(() => { if (active) setDetailLoading(false); });
    return () => { active = false; };
  }, [open, matchedPeriod?.id, matchedPeriod?.status, matchedPeriod?.revision, reloadTick]);

  if (!open) return null;

  const contracts = options?.contracts ?? [];
  const customers = [...new Map(contracts.map(c => [c.customerId, { id: c.customerId, label: c.customer }])).values()];
  const selectedContract = contracts.find(c => c.id === contractId);

  function changeContract(id: string) {
    setContractId(id);
    const selected = contracts.find(c => c.id === id);
    if (selected) setCustomerId(selected.customerId);
    setPeriods([]);
    setPeriodsLoading(false);
    setPeriodsError('');
    setBillingPeriod('');
    setDetail(undefined);
    setDetailLoading(false);
    setDetailError('');
    setSubmitError('');
    setReloadFailed(false);
  }

  const draftPeriods = periods.filter(p => p.status === 'Draft');
  const canSubmit = canSubmitLockRequest({
    contractId,
    billingPeriod,
    matchedPeriod,
    detail,
    busy,
    optionsLoading,
    periodsLoading,
    detailLoading,
    selectedContractValid: Boolean(selectedContract),
    optionsError,
    periodsError,
    detailError,
  });

  async function reloadContractAndDetail(periodId?: string): Promise<boolean> {
    if (!contractId) return false;
    try {
      const list = await outputsApi.contractPeriods(contractId);
      setPeriods(list);
      setPeriodsError('');
      const targetId = periodId ?? list.find(p => p.contractId === contractId && p.billingPeriod === billingPeriod)?.id;
      if (targetId && list.some(p => p.id === targetId && p.status === 'Draft')) {
        const fresh = await outputsApi.period(targetId);
        setDetail(fresh);
        setDetailError('');
      } else {
        setDetail(undefined);
      }
      return true;
    } catch {
      setDetail(undefined);
      return false;
    }
  }

  async function handleSubmit() {
    if (!detail || !canSubmitLockRequest({
      contractId,
      billingPeriod,
      matchedPeriod,
      detail,
      busy,
      optionsLoading,
      periodsLoading,
      detailLoading,
      selectedContractValid: Boolean(selectedContract),
      optionsError,
      periodsError,
      detailError,
    })) return;

    setBusy(true);
    setSubmitError('');
    setReloadFailed(false);
    try {
      const updated = await outputsApi.transition(detail.period, 'submit');
      onSubmitted(updated.period);
      onClose();
    } catch (err) {
      if (err instanceof ApiError && err.status === 404) {
        setDetail(undefined);
        await reloadContractAndDetail();
        onRefreshList();
        setSubmitError('Kỳ sản lượng không còn tồn tại hoặc bạn không còn quyền thao tác. Vui lòng chọn lại.');
      } else if (err instanceof ApiError && err.status === 409) {
        const reloaded = await reloadContractAndDetail(detail.period.id);
        onRefreshList();
        if (!reloaded) {
          setReloadFailed(true);
          setSubmitError('Không thể tải lại dữ liệu mới nhất. Vui lòng thử lại.');
        } else if (err.code === 'OUTPUT_STALE') {
          setSubmitError('Kỳ đã được cập nhật bởi thao tác khác. Dữ liệu mới nhất đã được tải lại để bạn kiểm tra.');
        } else if (err.code === 'OUTPUT_BLOCKED') {
          setSubmitError('Kỳ còn điều kiện chưa đạt để trình khóa. Danh sách vướng mắc mới nhất đã được cập nhật.');
        } else if (err.code === 'OUTPUT_LOCKED') {
          setSubmitError('Kỳ sản lượng đã được khóa. Trạng thái mới nhất đã được cập nhật.');
        } else {
          setSubmitError(`${outputError(err)} Dữ liệu mới nhất đã được tải lại.`);
        }
      } else {
        setSubmitError(outputError(err));
      }
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog
      role="dialog"
      title="Yêu cầu khóa kỳ"
      onClose={() => { if (!busy) onClose(); }}
      initialFocus="first"
      actions={
        <>
          <Button variant="secondary" disabled={busy} onClick={onClose}>Hủy</Button>
          <Button disabled={!canSubmit} onClick={handleSubmit}>
            {busy ? 'Đang gửi...' : 'Gửi yêu cầu khóa kỳ'}
          </Button>
        </>
      }
    >
      <div className="out-dialog-form">
        {optionsError && <Notice tone="danger">{optionsError}</Notice>}
        {submitError && (
          <Notice tone="danger">
            {submitError}
            {reloadFailed && (
              <>
                {' '}
                <Button variant="secondary" disabled={busy} onClick={() => setReloadTick(v => v + 1)}>
                  Thử lại
                </Button>
              </>
            )}
          </Notice>
        )}
        <SearchableChoiceField
          label="Khách hàng"
          placeholder="Tìm tên khách hàng"
          choices={customers}
          value={customerId}
          disabled={busy || optionsLoading}
          onChange={id => {
            setCustomerId(id);
            changeContract('');
          }}
        />
        <SearchableChoiceField
          label="Hợp đồng"
          placeholder="Tìm mã HĐ hoặc tên khách hàng"
          choices={contracts.filter(c => !customerId || c.customerId === customerId).map(c => ({ id: c.id, label: c.code, detail: c.customer }))}
          value={contractId}
          disabled={busy || optionsLoading}
          onChange={changeContract}
        />

        {contractId && (
          <>
            {periodsError && (
              <Notice tone="danger">
                {periodsError}{' '}
                <Button variant="secondary" disabled={busy} onClick={() => setReloadTick(v => v + 1)}>
                  Thử lại
                </Button>
              </Notice>
            )}
            {draftPeriods.length > 0 && (
              <label className="out-dialog-field">
                Kỳ chưa khóa hiện có
                <select
                  disabled={busy}
                  value={draftPeriods.some(p => p.billingPeriod === billingPeriod) ? billingPeriod : ''}
                  onChange={e => {
                    if (e.target.value) {
                      setDetail(undefined);
                      setDetailError('');
                      setBillingPeriod(e.target.value);
                    }
                    setSubmitError('');
                    setReloadFailed(false);
                  }}
                >
                  <option value="">Chọn kỳ chưa khóa</option>
                  {draftPeriods.map(p => (
                    <option key={p.id} value={p.billingPeriod}>
                      {formatPeriod(p.billingPeriod)}{p.returnReason ? ' (Cần hoàn thiện)' : ''}
                    </option>
                  ))}
                </select>
              </label>
            )}
            <label className="out-dialog-field">
              Kỳ ghi nhận *
              <DateInput
                type="month"
                disabled={busy}
                value={billingPeriod}
                onChange={e => {
                  setDetail(undefined);
                  setDetailError('');
                  setBillingPeriod(e.target.value);
                  setSubmitError('');
                  setReloadFailed(false);
                }}
              />
            </label>
          </>
        )}

        {contractId && billingPeriod && !periodsLoading && !periodsError && (
          <>
            {!matchedPeriod && (
              <Notice tone="warning">
                Chưa tìm thấy kỳ {formatPeriod(billingPeriod)} trong phạm vi chuẩn bị khóa kỳ. Nếu kỳ chưa phát sinh sản lượng, vui lòng ghi nhận sản lượng trước khi gửi yêu cầu khóa kỳ.{' '}
                <Link to={ROUTES.outputCreate}>Ghi nhận sản lượng</Link>
              </Notice>
            )}
            {matchedPeriod && matchedPeriod.status !== 'Draft' && (
              <Notice tone="info">
                Kỳ {formatPeriod(billingPeriod)} đang ở trạng thái{' '}
                <strong>
                  {matchedPeriod.status === 'Confirmed' ? 'Chờ xem xét'
                    : matchedPeriod.status === 'Locked' ? 'Đã khóa' : 'Đang mở khóa đặc biệt'}
                </strong>{' '}
                nên không thể gửi yêu cầu khóa kỳ lại.
              </Notice>
            )}
            {detailLoading && <p>Đang tải tổng hợp sản lượng và điều kiện khóa kỳ...</p>}
            {detailError && <Notice tone="danger">{detailError}</Notice>}
            {detail && matchedPeriod && detail.period.id === matchedPeriod.id && !detailLoading && !detailError && (
              <PeriodChecksSummary
                detail={detail}
                canViewSources={user?.permissions.has('outputs.create')}
                canReconcileArea={user?.permissions.has('outputs.adjust') && user.permissions.has('outputs.create')}
                compact
              />
            )}
          </>
        )}
      </div>
    </Dialog>
  );
}
