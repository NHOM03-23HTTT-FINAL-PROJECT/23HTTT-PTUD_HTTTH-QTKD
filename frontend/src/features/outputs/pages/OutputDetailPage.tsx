import { useEffect, useRef } from 'react';
import { Link, useLocation, useParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { ButtonLink } from '@/components/button/Button';
import { ROUTES } from '@/constants/routes';
import { contractOrigin } from '@/features/contracts/components/ContractOrigin';
import { outputsApi } from '../api/outputsApi';
import { EvidenceList } from '../components/OutputEvidence';
import { Facts, Notice, OutputHeader, Panel, RequestState } from '../components/OutputLayout';
import { LineBadge, PeriodBadge } from '../components/OutputStatus';
import { OutputReconciliation } from '../components/OutputReconciliation';
import { AdjustmentSummary } from '../components/OutputTable';
import { useOutputRequest } from '../hooks/useOutputRequest';
import { formatPeriod, outputDate, outputQuantity } from '../utils/outputFormat';

export function OutputDetailPage() {
  const id = useParams().id ?? '';
  const { hash, state } = useLocation();
  const fromContract = contractOrigin(state);
  const evidence = useRef<HTMLDivElement>(null);
  const { user } = useAuth();
  const query = useOutputRequest(() => outputsApi.get(id), id);
  const line = !query.pending && !query.error ? query.result : undefined;
  useEffect(() => {
    if (line && hash === '#chung-tu') evidence.current?.scrollIntoView({ block: 'start' });
  }, [line, hash]);
  const writable = line && line.periodStatus !== 'Locked' && line.inUnlockScope !== false && line.version !== null;
  const editable = writable && user?.permissions.has('outputs.adjust');
  const canCloseHold = writable && user?.permissions.has('outputs.lock');
  return <div className="out-page">
    <OutputHeader title={line ? line.code ?? 'Dữ liệu cũ' : 'Chi tiết sản lượng'} contract={fromContract} trail={fromContract ? line?.code ?? 'Chi tiết sản lượng' : 'Chi tiết sản lượng'}
      badge={line && <PeriodBadge status={line.periodStatus} />}
      subtitle={line && `${line.contractCode} · Kỳ ${formatPeriod(line.billingPeriod)}`}
      actions={<>
        {line && <ButtonLink to={ROUTES.outputHistory(line.periodId, line.id)} variant="secondary">Lịch sử điều chỉnh và phiên bản</ButtonLink>}
        {editable && <ButtonLink variant="secondary" to={ROUTES.outputEdit(id)}>Điều chỉnh</ButtonLink>}</>} />
    <RequestState {...query} />
    {line && <div className="out-split">
      <div className="out-stack">
        <Panel title="Thông tin bản ghi"><Facts values={[
          ['Khách hàng', line.customer], ['Hợp đồng', line.contractCode], ['Loại dịch vụ', line.service],
          ['Khu vực lưu trên bản ghi', [line.areaCode, line.areaName].filter(Boolean).join(' · ') || '—'],
          ['Số lượng', outputQuantity(line.quantity, line.unit)], ['Thời điểm thực hiện', outputDate(line.performedAt)],
          ['Kỳ ghi nhận', formatPeriod(line.billingPeriod)], ['Tình trạng kỳ', <PeriodBadge status={line.periodStatus} />],
        ]} /></Panel>
        {line.periodStatus !== 'Locked' && <Notice>Số liệu kỳ chưa khóa. Số liệu còn có thể thay đổi sau đối soát và điều chỉnh.</Notice>}
        {line.periodStatus === 'Adjusting' && line.inUnlockScope === false && <Notice tone="warning">
          Bản ghi ngoài phạm vi mở khóa đã duyệt. Liên hệ Trưởng phòng nếu cần trình thêm sau khi khóa lại.
        </Notice>}
        {line.periodStatus === 'Adjusting' && line.inUnlockScope && line.areaSourceId && <Notice>
          Bản ghi dùng dữ liệu đã xác nhận tại khu vực.
          {line.areaCode && user?.permissions.has('areas.view') && <> <Link to={`${ROUTES.areaDetail(line.areaCode)}?tab=san-luong`}>Xem khu vực</Link>.</>}
          {user?.permissions.has('outputs.create') && <> <Link to={`${ROUTES.outputSources}?source=${line.areaSourceId}`}>Tiếp nhận bản xác nhận lại</Link>.</>}
        </Notice>}
        {(editable || canCloseHold) && <OutputReconciliation line={line} canOpen={Boolean(editable)} canClose={Boolean(canCloseHold)} />}
        {line.status === null && line.version !== null && <Notice tone="warning">Bản ghi cũ chưa được xác nhận. Cần đối chiếu chứng từ và điều chỉnh hợp lệ trước khi trình khóa kỳ.</Notice>}
        {line.adjustments.length > 0 && <Panel title="Điều chỉnh đã thực hiện">
          <ul className="out-checklist">{line.adjustments.map(change => <li key={change.version}>
            <AdjustmentSummary change={change} /><p>{change.reason} · {outputDate(change.changedAt)}</p>
            <EvidenceList line={line.id} files={line.files.filter(file => file.id === change.attachmentId)} />
          </li>)}</ul>
        </Panel>}
      </div>
      <div className="out-stack">
        <div id="chung-tu" ref={evidence}><Panel title="Nguồn và chứng từ">
          <p>{line.sourceKind === 'Area' ? 'Dữ liệu khu vực' : line.sourceKind ? 'Chứng từ vận hành' : 'Nguồn chưa được lưu trong dữ liệu cũ'}</p>
          {line.sourceKey && <p>{line.sourceKey}{line.areaSourceRevision && ` · Phiên bản nguồn ${line.areaSourceRevision}`}</p>}
          <EvidenceList line={line.id} files={line.files} />
        </Panel></div>
        <Panel title="Thông tin ghi nhận"><Facts values={[
          ['Trạng thái xác nhận', <LineBadge status={line.status} />], ['Phiên bản', line.version ? `v${line.version}` : '—'],
          ['Người ghi nhận', line.recordedBy], ['Thời điểm ghi nhận', outputDate(line.recordedAt)],
        ]} /></Panel>
      </div>
    </div>}
  </div>;
}
