import { useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { Alert } from '@/components/feedback/Alert';
import { Dialog } from '@/components/feedback/Dialog';
import { SelectField } from '@/components/form/SelectField';
import { useOutputRequest } from '@/features/outputs/hooks/useOutputRequest';
import { formatDate, formatDateTime } from '@/utils/format';
import { contractAreasApi, type ContractAreaDocument, type ContractAreaQueue } from '../api/contractAreasApi';
import { Summary } from '../components/ContractFormParts';
import { documentErrorMessage } from '../utils/documentPresentation';
import './Contracts.css';
import '@/features/payments/components/Payments.css';

/** Trưởng phòng Khai thác gán khu vực cho dịch vụ của hợp đồng, phụ lục đang soạn. */
export function ContractAreasPage() {
  const [params, setParams] = useSearchParams();
  const request = useOutputRequest((signal) => contractAreasApi.pending(signal), '', documentErrorMessage);
  const queue = request.result ?? request.previousResult;
  const [notice, setNotice] = useState('');
  const requested = params.get('ma');
  const selected = queue?.items.find((item) => item.code === requested);
  const open = (code: string | null) => { setNotice(''); setParams(code ? { ma: code } : {}); };

  const columns: Column<ContractAreaDocument>[] = [
    {
      key: 'code', header: 'Hồ sơ',
      render: (row) => <><strong>{row.code}</strong><span className="pay-sub">{row.parentCode ? `Phụ lục của ${row.parentCode}` : 'Hợp đồng'} · {row.title}</span></>,
    },
    { key: 'customer', header: 'Khách hàng', render: (row) => row.customerName },
    { key: 'services', header: 'Dịch vụ chờ gán', render: (row) => row.services.map((item) => item.serviceName).join(', ') },
    { key: 'period', header: 'Thời hạn', width: 190, render: (row) => `${formatDate(row.effectiveFrom)} – ${formatDate(row.effectiveTo)}` },
    {
      key: 'owner', header: 'Người phụ trách', width: 180,
      render: (row) => <><span>{row.ownerName}</span><span className="pay-sub">{formatDateTime(row.updatedAt)}</span></>,
    },
    { key: 'action', header: 'Thao tác', width: 130, render: (row) => <Button variant="secondary" onClick={() => open(row.code)}>Gán khu vực</Button> },
  ];

  return (
    <div className="pay-page">
      <nav className="breadcrumb" aria-label="Đường dẫn">
        <span>Khu vực</span>
        <span className="breadcrumb__separator">/</span>
        <span className="breadcrumb__current" aria-current="page">Gán khu vực cho hợp đồng</span>
      </nav>
      <div className="page-header">
        <div className="page-header__title">
          <h1>Gán khu vực cho hợp đồng</h1>
          <p>Hợp đồng và phụ lục đang soạn có dịch vụ gắn mặt bằng chưa có khu vực, hoặc khu vực đã tạm ngưng.</p>
        </div>
      </div>
      {notice && <Alert tone="success" title="Đã gán khu vực">{notice}</Alert>}
      {requested && request.result && !selected && !notice && (
        <Alert tone="info" title="Hồ sơ không còn chờ gán khu vực">{requested} đã được gán đủ khu vực hoặc không còn ở giai đoạn soạn thảo.</Alert>
      )}
      {request.error && (
        <Alert tone="danger" title="Không tải được danh sách" action={<Button variant="secondary" onClick={request.retry}>Thử lại</Button>}>
          {request.error}
        </Alert>
      )}
      <div className={request.pending ? 'is-busy' : undefined} aria-busy={request.pending}>
        <DataTable columns={columns} rows={queue?.items ?? []} rowKey={(row) => row.code} paginationUnit="hồ sơ"
          emptyText={request.pending ? 'Đang tải dữ liệu…' : 'Không có hồ sơ chờ gán khu vực.'} />
      </div>
      {queue && selected && (
        <AssignAreasDialog key={`${selected.code}-${selected.version}`} document={selected} areas={queue.areas} onClose={() => open(null)}
          onReload={request.retry}
          onDone={() => { open(null); setNotice(`${selected.code}: đã lưu khu vực và thông báo cho ${selected.ownerName}.`); request.retry(); }} />
      )}
    </div>
  );
}

function AssignAreasDialog({ document, areas, onClose, onReload, onDone }: {
  document: ContractAreaDocument; areas: ContractAreaQueue['areas']; onClose: () => void; onReload: () => void; onDone: () => void;
}) {
  const [chosen, setChosen] = useState<Record<string, string>>({});
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');
  const assignments = document.services.flatMap(({ itemId }) => (chosen[itemId] ? [{ itemId, areaCode: chosen[itemId] }] : []));

  async function save() {
    setSaving(true);
    setError('');
    try {
      await contractAreasApi.assign(document.code, document.version, assignments);
      onDone();
    } catch (cause) {
      setError(documentErrorMessage(cause));
      setSaving(false);
    }
  }

  return (
    <Dialog title={`Gán khu vực cho ${document.code}`} role="dialog" width={640} initialFocus="first" onClose={() => { if (!saving) onClose(); }}
      actions={<>
        <Button variant="secondary" disabled={saving} onClick={onClose}>Hủy</Button>
        <Button disabled={saving || assignments.length === 0} onClick={() => void save()}>{saving ? 'Đang lưu…' : 'Lưu khu vực'}</Button>
      </>}>
      {error && <Alert tone="danger" title="Chưa gán được khu vực" action={<button type="button" className="alert__link" onClick={onReload}>Tải lại</button>}>{error}</Alert>}
      <dl className="contract-summary">
        <Summary label="Tên hồ sơ" value={document.title} />
        <Summary label="Khách hàng" value={document.customerName} />
        <Summary label="Thời hạn" value={`${formatDate(document.effectiveFrom)} – ${formatDate(document.effectiveTo)}`} />
        <Summary label="Người phụ trách" value={document.ownerName} />
      </dl>
      {document.services.map((item) => {
        const options = areas.filter((area) => area.serviceCode === item.serviceCode).map((area) => ({ value: area.areaCode, label: `${area.areaCode} · ${area.areaName}` }));
        const quantity = item.estimatedQuantity == null ? '' : ` · ước tính ${item.estimatedQuantity.toLocaleString('vi-VN')} ${item.unit}`;
        return (
          <div key={item.itemId}>
            <SelectField label={`${item.serviceName}${quantity}`} placeholder="Chọn khu vực" options={options} value={chosen[item.itemId] ?? ''} disabled={saving || options.length === 0}
              onChange={(areaCode) => setChosen((current) => ({ ...current, [item.itemId]: areaCode }))} />
            {item.suspendedArea && <p className="field__hint">Khu vực {item.suspendedArea} đã gán trước đó đang tạm ngưng.</p>}
            {options.length === 0 && <p className="field__hint">Chưa có khu vực Hoạt động nào cung cấp dịch vụ này. Thêm dịch vụ vào khu vực trước khi gán.</p>}
          </div>
        );
      })}
    </Dialog>
  );
}
