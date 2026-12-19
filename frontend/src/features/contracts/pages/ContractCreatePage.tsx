import { ContractWorkspaceTabs } from '../components/ContractWorkspaceTabs';
import { ContractManagementCard } from '../components/ContractManagementCard';
import { ContractSidebar } from '../components/ContractRelatedRecords';
import { useContractStepScroll } from '../hooks/useContractStepScroll';
import { useRef, useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { useSession, useUnsavedChanges } from '@/app/providers/SessionProvider';
import { Button } from '@/components/button/Button';
import { DraftBanner, DraftNote } from '@/components/draft/DraftStatus';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { useFormDraft } from '@/hooks/useFormDraft';
import type { Customer } from '@/features/customers/types/customer';
import { contractsApi, hasMissingSavedEstimates } from '../api/contractsApi';
import { draftKeys, draftStore } from '@/lib/drafts/draftStore';
import { ContractFormFields } from '../components/ContractFormParts';
import { FileUploadField, type UploadedFile } from '../components/ContractFileUpload';
import { PriceListCreatePage } from '@/features/pricing/pages/PriceListCreatePage';
import { newId, useContractDraftForm } from '../hooks/useContractDraftForm';
import { CreateContractError, type Contract, type ContractDraft } from '../types/contract';
import {
  countContractErrors,
  EMPTY_CONTRACT_DRAFT,
  isContractDraftEmpty,
  validateContractDraft,
} from '../utils/contractValidation';
import type { ContractDetailState } from './ContractDetailPage';
import './Contracts.css';

const FORM_ID = 'create-contract-form';

type ContractAlert =
  | { kind: 'invalid'; count: number }
  | { kind: 'customer-inactive' }
  | { kind: 'area-inactive' }
  | { kind: 'save-failed' }
  | { kind: 'network' }
  | { kind: 'forbidden' }
  | { kind: 'request-conflict' };

/** SYS-CTR-01 · Tạo hồ sơ hợp đồng – chỉ lưu Nháp, chưa khởi tạo quy trình phê duyệt. */
export function ContractCreatePage() {
  const { user } = useAuth();
  const { endSession } = useSession();
  const navigate = useNavigate();
  const formRef = useRef<HTMLFormElement>(null);
  useContractStepScroll(formRef);
  const requestId = useRef(newId());
  const form = useContractDraftForm(EMPTY_CONTRACT_DRAFT);
  const { values, options } = form;
  const [alert, setAlert] = useState<ContractAlert | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [leaveTo, setLeaveTo] = useState<string | null>(null);
  const [attachments, setAttachments] = useState<UploadedFile[]>([]);
  const [attachmentError, setAttachmentError] = useState('');
  const inFlight = useRef(false);
  const saveDestination = useRef<'detail' | 'price'>('detail');
  const [savedContract, setSavedContract] = useState<Contract>();
  const [priceOpen, setPriceOpen] = useState(false);
  const [priceRefresh, setPriceRefresh] = useState(0);

  const selectedCustomer = options.customers.find((customer) => customer.code === values.customerCode);
  const dirty = !isContractDraftEmpty(values);
  const [formStore] = useState(() => draftStore<ContractDraft>(draftKeys.newContract));
  const draft = useFormDraft({
    store: formStore,
    value: values,
    dirty,
    enabled: !submitting && !savedContract,
    onRestore: form.setValues,
    onReset: () => form.setValues(EMPTY_CONTRACT_DRAFT),
  });
  useUnsavedChanges(!savedContract && (dirty || attachments.length) ? `Tạo hợp đồng – ${values.title.trim() || 'chưa nhập tên'}` : null);

  if (!user) return null;

  async function save(destination = saveDestination.current) {
    if (inFlight.current || !user || form.optionsLoading || form.optionsError) return;
    if (savedContract) {
      if (destination === 'price') setPriceOpen(true);
      else navigate(ROUTES.contractDetail(savedContract.code), { replace: true });
      return;
    }
    saveDestination.current = destination;
    form.setAttempted(true);
    form.setServerErrors({});
    setAlert(null);
    const nextErrors = validateContractDraft(values);
    if (Object.keys(nextErrors).length > 0) {
      setAlert({ kind: 'invalid', count: countContractErrors(nextErrors) });
      window.requestAnimationFrame(() =>
        formRef.current?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus(),
      );
      return;
    }
    inFlight.current = true;
    setSubmitting(true);
    try {
      await draft.flush();
      const result = await contractsApi.create({
        userId: user.id,
        signedInAt: user.signedInAt,
        idempotencyKey: requestId.current,
        draft: values,
      });
      const state: ContractDetailState = { created: true, replayed: result.replayed,
        estimateSaveFailed: hasMissingSavedEstimates(values, result.contract) };
      draft.done();
      const current = result.replayed && attachments.length
        ? await contractsApi.getDetail({ code: result.contract.code }).catch(() => null)
        : result.contract;
      const newFiles = attachments.filter(file => !current?.attachments.some(saved => saved.name === file.name && saved.size === file.size));
      if (newFiles.length) {
        if (current) {
          try {
            await contractsApi.appendAttachments(current, newFiles);
          } catch {
            state.attachmentUploadFailed = true;
          }
        } else state.attachmentUploadFailed = true;
      }
      if (destination === 'price' && !state.attachmentUploadFailed && !state.estimateSaveFailed) {
        setSavedContract(result.contract);
        setPriceOpen(true);
      } else navigate(ROUTES.contractDetail(result.contract.code), { replace: true, state });
    } catch (error) {
      if (!(error instanceof CreateContractError)) setAlert({ kind: 'network' });
      else {
        form.setServerErrors(error.fieldErrors ?? {});
        switch (error.code) {
          case 'SESSION_ENDED':
            endSession(error.sessionStatus ?? 'disabled');
            break;
          case 'CUSTOMER_INACTIVE':
            setAlert({ kind: 'customer-inactive' });
            break;
          case 'AREA_INACTIVE':
            setAlert({ kind: 'area-inactive' });
            break;
          case 'SAVE_FAILED':
            setAlert({ kind: 'save-failed' });
            break;
          case 'FORBIDDEN':
            setAlert({ kind: 'forbidden' });
            break;
          case 'VALIDATION':
            setAlert({ kind: 'invalid', count: countContractErrors(error.fieldErrors ?? {}) });
            break;
          case 'IDEMPOTENCY_CONFLICT':
            setAlert({ kind: 'request-conflict' });
            break;
          default:
            setAlert({ kind: 'network' });
        }
      }
      window.requestAnimationFrame(() =>
        formRef.current?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus(),
      );
    } finally {
      inFlight.current = false;
      setSubmitting(false);
    }
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    void save('detail');
  }

  return (
    <>
      <nav className="breadcrumb" aria-label="Đường dẫn">
        <span>Hợp đồng</span>
        <span className="breadcrumb__separator">/</span>
        <span className="breadcrumb__current" aria-current="page">
          Tạo hợp đồng
        </span>
      </nav>

      <div className="page-header">
        <div className="page-header__title">
          <h1>Tạo hợp đồng</h1>
        </div>
      </div>
      <ContractWorkspaceTabs onNavigate={to => {
        if (submitting) return;
        if (!savedContract && (dirty || attachments.length)) setLeaveTo(to);
        else navigate(to);
      }} />

      <DraftBanner draft={draft} disabled={submitting} />
      {alert && (
        <ContractAlertBanner
          alert={alert}
          retrying={submitting}
          onRetry={() => void save()}
          customer={selectedCustomer}
        />
      )}

      <div className="contract-layout">
        <form
          ref={formRef}
          id={FORM_ID}
          className="contract-card contract-form"
          noValidate
          onSubmit={handleSubmit}
          aria-busy={submitting}
        >
          <ContractFormFields form={form} disabled={submitting || !!savedContract} />
        </form>

        <ContractSidebar key={priceRefresh} records={savedContract ? { code: savedContract.code, canAddPrice: true } : undefined} pendingPriceAction={!savedContract &&
          <button type="button" className="contract-related__button contract-related__button--add" aria-label="Thêm bảng giá" title="Thêm bảng giá"
            disabled={submitting || form.optionsLoading || form.optionsError}
            onClick={() => void save('price')}><span aria-hidden="true">+</span></button>
        }>
          <section className="side-card">
            <FileUploadField headerTitle="Tệp đính kèm" hint="Tệp được tải lên khi lưu nháp."
              label="Tệp hợp đồng" buttonLabel="Thêm tệp" files={attachments} disabled={submitting || !!savedContract}
              error={attachmentError} onChange={files => {
                const valid = files.filter(file => file.size > 0 && file.size <= 20 * 1024 * 1024 &&
                  file.name.length <= 255 && /\.(pdf|docx?|xlsx?|jpe?g|png)$/i.test(file.name));
                setAttachmentError(valid.length === files.length ? '' : 'Chọn tệp đúng định dạng, tối đa 20 MB và 255 ký tự tên tệp.');
                setAttachments(valid);
              }} />
          </section>
          <ContractManagementCard fields={[
            ['Mã hợp đồng', savedContract?.code ?? 'Chưa cấp'],
            ['Trạng thái', <StatusBadge label="Nháp" tone="neutral" />],
            ['Người phụ trách', user.fullName],
            ['Thời điểm tạo', savedContract ? new Date(savedContract.createdAt).toLocaleString('vi-VN') : 'Chưa lưu'],
          ]} />
          <section className="side-card">
            <h2 className="side-card__title">Quy tắc nhập liệu</h2>
            <ul className="side-card__notes">
              <li>Khách hàng phải đang Hoạt động.</li>
              <li>Ngày kết thúc không trước ngày bắt đầu.</li>
              <li>Giá trị hợp đồng phải lớn hơn 0.</li>
              <li>Hạng mục gắn mặt bằng phải chọn khu vực Hoạt động.</li>
              <li>Lưu nháp không gửi hồ sơ phê duyệt.</li>
            </ul>
          </section>
        </ContractSidebar>
      </div>

        <div className="contract-form-actions">
          {!savedContract && <DraftNote draft={draft} />}
          <Button
            variant="secondary"
            disabled={submitting}
            onClick={() => (!savedContract && (dirty || attachments.length) ? setLeaveTo(ROUTES.contracts) : navigate(ROUTES.contracts))}
          >
            {savedContract ? 'Về danh sách' : 'Hủy'}
          </Button>
          <Button
            type="submit"
            form={FORM_ID}
            disabled={submitting || form.optionsLoading || form.optionsError}
          >
            {savedContract ? 'Xem hợp đồng' : submitting ? 'Đang lưu…' : 'Lưu nháp'}
          </Button>
        </div>

      {priceOpen && savedContract && <PriceListCreatePage embedded={{
        code: savedContract.code,
        onClose: () => setPriceOpen(false),
        onCreated: () => {
          setPriceOpen(false);
          setPriceRefresh(value => value + 1);
        },
      }} />}
      {leaveTo && (
        <Dialog
          title="Rời biểu mẫu tạo hợp đồng?"
          width={480}
          initialFocus="first"
          onClose={() => setLeaveTo(null)}
          actions={
            <>
              <Button variant="secondary" onClick={() => setLeaveTo(null)}>
                Tiếp tục nhập
              </Button>
              <Button variant="danger" onClick={() => navigate(leaveTo)}>
                Rời biểu mẫu
              </Button>
            </>
          }
        >
          <p className="dialog__body">
            Thông tin đã nhập được giữ trong bản nháp của bạn; mở lại Tạo hợp đồng để tiếp tục. Hệ thống chưa tạo hồ sơ
            hợp đồng.
            {attachments.length > 0 && ' Các tệp đã chọn chưa được tải lên và cần chọn lại khi mở biểu mẫu.'}
          </p>
        </Dialog>
      )}
    </>
  );
}

function ContractAlertBanner({
  alert,
  retrying,
  onRetry,
  customer,
}: {
  alert: ContractAlert;
  retrying: boolean;
  onRetry: () => void;
  customer?: Customer;
}) {
  if (alert.kind === 'request-conflict')
    return (
      <Alert tone="warning" title="Yêu cầu trước đã có kết quả với nội dung khác">
        Mở danh sách hợp đồng để kiểm tra hồ sơ đã lưu trước khi tạo thêm. Nội dung đang nhập vẫn được giữ
        nguyên.
      </Alert>
    );
  if (alert.kind === 'invalid')
    return (
      <Alert tone="danger" title={`Chưa thể lưu hợp đồng – còn ${alert.count} thông tin cần kiểm tra`}>
        Bổ sung hoặc sửa các trường được đánh dấu. Nội dung đã nhập được giữ nguyên.
      </Alert>
    );
  if (alert.kind === 'customer-inactive')
    return (
      <Alert tone="danger" title="Khách hàng không thể dùng để lập hợp đồng">
        {customer ? `${customer.code} · ${customer.name}` : 'Khách hàng đã chọn'} không còn ở trạng thái Hoạt
        động. Chọn khách hàng khác để tiếp tục; hồ sơ chưa được lưu.
      </Alert>
    );
  if (alert.kind === 'area-inactive')
    return (
      <Alert tone="danger" title="Khu vực thực hiện không còn hợp lệ">
        Chọn lại khu vực đang Hoạt động cho các hạng mục được đánh dấu. Nội dung khác được giữ nguyên.
      </Alert>
    );
  if (alert.kind === 'forbidden')
    return (
      <Alert tone="danger" title="Không có quyền tạo hợp đồng">
        Quyền của tài khoản đã thay đổi nên hồ sơ chưa được lưu.
      </Alert>
    );
  const action = (
    <button type="button" className="alert__link" disabled={retrying} onClick={onRetry}>
      {retrying ? 'Đang kiểm tra…' : 'Kiểm tra kết quả và thử lại'}
    </button>
  );
  return (
    <Alert
      tone="danger"
      title={alert.kind === 'save-failed' ? 'Không thể tạo hợp đồng' : 'Chưa nhận được kết quả lưu hồ sơ'}
      action={action}
    >
      Hệ thống chưa ghi nhận hồ sơ. Nội dung đã nhập vẫn được giữ; khi thử lại, hệ thống kiểm tra yêu cầu cũ
      và không tạo hồ sơ trùng.
    </Alert>
  );
}
