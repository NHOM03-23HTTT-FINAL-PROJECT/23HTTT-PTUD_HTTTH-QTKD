import { useParams } from 'react-router-dom';
import { useAuth } from '@/app/providers/AuthProvider';
import { ButtonLink } from '@/components/button/Button';
import { ROUTES } from '@/constants/routes';
import { outputsApi } from '../api/outputsApi';
import { EvidenceList } from '../components/OutputEvidence';
import { Facts, Notice, OutputHeader, Panel, RequestState } from '../components/OutputLayout';
import { LineBadge, PeriodBadge } from '../components/OutputStatus';
import { AdjustmentSummary } from '../components/OutputTable';
import { useOutputRequest } from '../hooks/useOutputRequest';
import { formatPeriod, outputDate, outputQuantity } from '../utils/outputFormat';

export function OutputDetailPage() {
  const id = useParams().id ?? '';
  const { user } = useAuth();
  const query = useOutputRequest(() => outputsApi.get(id), id);
  const line = !query.pending && !query.error ? query.result : undefined;
  const editable = line && line.periodStatus !== 'Locked' && line.version !== null && user?.permissions.has('outputs.adjust');
  return <div className="out-page">
    <OutputHeader title="Chi tiết sản lượng"
      subtitle={line && `${line.code ?? 'Dữ liệu cũ'} · ${line.contractCode} · Kỳ ${formatPeriod(line.billingPeriod)}`}
      actions={<><ButtonLink to={ROUTES.outputs} variant="secondary">Về danh sách</ButtonLink>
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
        {line.status === null && line.version !== null && <Notice tone="warning">Bản ghi cũ chưa được xác nhận. Cần đối chiếu chứng từ và điều chỉnh hợp lệ trước khi trình khóa kỳ.</Notice>}
        {line.adjustments.length > 0 && <Panel title="Điều chỉnh đã thực hiện">
          <ul className="out-checklist">{line.adjustments.map(change => <li key={change.version}>
            <AdjustmentSummary change={change} /><p>{change.reason} · {outputDate(change.changedAt)}</p>
            <EvidenceList line={line.id} files={line.files.filter(file => file.id === change.attachmentId)} />
          </li>)}</ul>
        </Panel>}
      </div>
      <div className="out-stack">
        <Panel title="Nguồn và chứng từ">
          <p>{line.sourceKind === 'Area' ? 'Dữ liệu khu vực' : line.sourceKind ? 'Chứng từ vận hành' : 'Nguồn chưa được lưu trong dữ liệu cũ'}</p>
          {line.sourceKey && <p>{line.sourceKey}{line.areaSourceRevision && ` · Phiên bản nguồn ${line.areaSourceRevision}`}</p>}
          <EvidenceList line={line.id} files={line.files} />
        </Panel>
        <Panel title="Thông tin ghi nhận"><Facts values={[
          ['Trạng thái xác nhận', <LineBadge status={line.status} />], ['Phiên bản', line.version ? `v${line.version}` : '—'],
          ['Người ghi nhận', line.recordedBy], ['Thời điểm ghi nhận', outputDate(line.recordedAt)],
        ]} /></Panel>
      </div>
    </div>}
  </div>;
}
