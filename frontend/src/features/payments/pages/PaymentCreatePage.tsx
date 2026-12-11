import { useEffect, useRef, useState } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { Button, ButtonLink } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { useToast } from '@/components/feedback/Toast';
import { SelectField } from '@/components/form/SelectField';
import { ROUTES } from '@/constants/routes';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatPeriod } from '@/features/outputs/utils/outputFormat';
import { formatDateTime } from '@/utils/format';
import { paymentsApi } from '../api/paymentsApi';
import { PaymentBreadcrumb, PaymentCard, PaymentFacts, PaymentLinesTable } from '../components/PaymentParts';
import type { PaymentCheckResult, PaymentIssue } from '../types/payment';
import { paymentError } from '../utils/paymentFormat';

export function PaymentCreatePage() {
  const navigate = useNavigate();
  const { showToast } = useToast();
  const options = useOutputRequest(() => paymentsApi.options());
  const contracts = options.result?.contracts ?? [];
  const [customerId, setCustomerId] = useState('');
  const [contractId, setContractId] = useState('');
  const [period, setPeriod] = useState('');
  const [check, setCheck] = useState<PaymentCheckResult>();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [params] = useSearchParams();
  const handoff = useRef(false);
  const [handoffMissing, setHandoffMissing] = useState(false);

  const customers = [...new Map(contracts.map((c) => [c.customerId, c])).values()];
  const customerContracts = contracts.filter((c) => c.customerId === customerId);
  const contract = contracts.find((c) => c.contractId === contractId);

  useEffect(() => {
    const wanted = params.get('contract');
    if (!wanted || !options.result || handoff.current) return;
    handoff.current = true;
    const target = options.result.contracts.find((c) => c.contractId === wanted);
    const wantedPeriod = params.get('period') ?? '';
    if (!target) { setHandoffMissing(true); return; }
    setCustomerId(target.customerId);
    setContractId(target.contractId);
    if (!target.periods.includes(wantedPeriod)) { setHandoffMissing(true); return; }
    setPeriod(wantedPeriod);
    void run(async () => setCheck(await paymentsApi.check(target.contractId, wantedPeriod)));
  }, [options.result, params]);

  function choose(next: { customerId?: string; contractId?: string; period?: string }) {
    if (next.customerId !== undefined) { setCustomerId(next.customerId); setContractId(''); setPeriod(''); }
    if (next.contractId !== undefined) { setContractId(next.contractId); setPeriod(''); }
    if (next.period !== undefined) setPeriod(next.period);
    setCheck(undefined);
    setError('');
    if (next.period) void run(async () => setCheck(await paymentsApi.check(contractId, next.period!)));
  }

  async function run(action: () => Promise<void>) {
    setBusy(true);
    setError('');
    try { await action(); } catch (failure) { setError(paymentError(failure)); }
    finally { setBusy(false); }
  }

  const create = () => run(async () => {
    try {
      const detail = await paymentsApi.create(contractId, period, check!.preview!.sourceToken);
      showToast({ title: 'Đã lập bảng thanh toán nháp', description: `${detail.code} · Kỳ ${formatPeriod(detail.billingPeriod)}` });
      navigate(ROUTES.paymentDetail(detail.code));
    } catch (failure) {
      if (failure instanceof ApiError && failure.status === 409) setCheck(await paymentsApi.check(contractId, period));
      throw failure;
    }
  });

  const preview = check?.preview;
  return (
    <div className="pay-page">
      <PaymentBreadcrumb current="Lập bảng thanh toán" />
      <div className="page-header">
        <div className="page-header__title">
          <h1>Lập bảng thanh toán</h1>
          <p>Chọn hợp đồng và kỳ đã khóa sản lượng. Đơn giá theo bảng giá có hiệu lực trong kỳ.</p>
        </div>
        <div className="page-header__actions">
          <ButtonLink to={ROUTES.payments} variant="secondary">Hủy</ButtonLink>
          <Button disabled={busy || !check?.canCreate} onClick={create}>Lập bảng nháp</Button>
        </div>
      </div>

      {options.error && (
        <Alert tone="danger" title="Không tải được danh sách hợp đồng" action={<Button variant="secondary" onClick={options.retry}>Thử lại</Button>}>
          {options.error}
        </Alert>
      )}

      <PaymentCard title="Hợp đồng và kỳ thanh toán" subtitle="Chỉ hiển thị hợp đồng và kỳ đủ điều kiện lập bảng: kỳ đã khóa sản lượng, có đủ đơn giá và chưa có bảng thanh toán.">
        <div className="pay-grid">
          <SelectField label="Khách hàng" required placeholder={options.pending ? 'Đang tải…' : 'Chọn khách hàng'} value={customerId}
            disabled={options.pending} onChange={(value) => choose({ customerId: value })}
            options={customers.map((c) => ({ value: c.customerId, label: c.customerName }))} />
          <SelectField label="Hợp đồng" required placeholder="Chọn hợp đồng" value={contractId} disabled={!customerId}
            onChange={(value) => choose({ contractId: value })}
            options={customerContracts.map((c) => ({ value: c.contractId, label: c.contractCode }))} />
          <SelectField label="Kỳ thanh toán" required placeholder="Chọn kỳ" value={period} disabled={!contract}
            onChange={(value) => choose({ period: value })}
            options={(contract?.periods ?? []).map((p) => ({ value: p, label: formatPeriod(p) }))} />
        </div>
        {options.result && contracts.length === 0 && <p className="pay-empty">Hiện không có hợp đồng nào có kỳ đủ điều kiện lập bảng thanh toán.</p>}
        {busy && !check && <p role="status">Đang tải dữ liệu nguồn…</p>}
      </PaymentCard>

      {handoffMissing && (
        <Alert tone="warning" title="Chưa chọn sẵn được hợp đồng và kỳ từ hồ sơ tính phí">
          Hợp đồng hoặc kỳ đã chọn chưa đủ điều kiện lập bảng (kỳ chưa khóa sản lượng, thiếu đơn giá hoặc đã có bảng thanh toán). Vui lòng chọn lại.
        </Alert>
      )}

      {error && (
        <Alert tone="danger" title="Chưa lập được bảng thanh toán"
          action={period && !check ? <Button variant="secondary" onClick={() => choose({ period })}>Thử lại</Button> : undefined}>
          {error}
        </Alert>
      )}
      {check?.issues.map((issue) => <IssueAlert key={issue.code} issue={issue} tone="danger" existing={check.existing?.code} />)}
      {check?.warnings.map((issue) => <IssueAlert key={issue.code} issue={issue} tone="warning" />)}
      {check?.canCreate && (
        <Alert tone="success" title="Đủ điều kiện lập bảng thanh toán">
          Sản lượng đã khóa và có đủ đơn giá cho mọi dòng dịch vụ.
        </Alert>
      )}

      {preview && (
        <PaymentCard title="Dữ liệu nguồn (chỉ xem)" subtitle="Sản lượng và đơn giá lấy từ dữ liệu đã duyệt, không chỉnh sửa tại đây.">
          <PaymentFacts values={[
            ['Phiên bản sản lượng', `Phiên bản ${preview.volumeRevision}`],
            ['Người khóa', preview.lockedBy],
            ['Thời điểm khóa', preview.lockedAt ? formatDateTime(preview.lockedAt) : null],
            ['Bảng giá áp dụng', preview.priceList],
          ]} />
          <PaymentLinesTable withAmount={false} lines={preview.lines.map((line) => ({ ...line, key: line.volumeLineId }))} />
        </PaymentCard>
      )}
    </div>
  );
}

function IssueAlert({ issue, tone, existing }: { issue: PaymentIssue; tone: 'danger' | 'warning'; existing?: string }) {
  const title = tone === 'warning' ? 'Lưu ý' : existing && issue.code === 'PAYMENT_IN_PROGRESS' ? 'Đã có bảng thanh toán đang xử lý' : 'Chưa đủ điều kiện lập bảng';
  return (
    <Alert tone={tone} title={title}
      action={existing && issue.code === 'PAYMENT_IN_PROGRESS' ? <Link to={ROUTES.paymentDetail(existing)}>Mở bảng {existing}</Link> : undefined}>
      {issue.message}
      {issue.items && issue.items.length > 0 && <>: {issue.items.join('; ')}</>}
    </Alert>
  );
}
