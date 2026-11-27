import { useState } from 'react';
import { useAuth } from '@/app/providers/AuthProvider';
import { Button, ButtonLink } from '@/components/button/Button';
import { ROUTES } from '@/constants/routes';
import { outputsApi } from '../api/outputsApi';
import { ChoiceField } from '../components/OutputFormFields';
import { OutputHeader, Panel, RequestState } from '../components/OutputLayout';
import { OutputTable } from '../components/OutputTable';
import { useOutputRequest } from '../hooks/useOutputRequest';

const filters = { customerId: '', contractId: '', serviceId: '', areaId: '', from: '', to: '', status: '' };

export function OutputListPage() {
  const { user } = useAuth();
  const [draft, setDraft] = useState(filters);
  const [applied, setApplied] = useState(filters);
  const [page, setPage] = useState(1);
  const options = useOutputRequest(outputsApi.options);
  const query = new URLSearchParams({ page: String(page), ...Object.fromEntries(Object.entries(applied).filter(([, value]) => value)) });
  const data = useOutputRequest(() => outputsApi.list(query), query.toString());
  const contracts = options.result?.contracts ?? [];
  const customers = [...new Map(contracts.map(item => [item.customerId, { id: item.customerId, label: item.customer }])).values()];
  const change = (field: keyof typeof filters, value: string) => setDraft(old => ({
    ...old, [field]: value, ...(field === 'customerId' ? { contractId: '' } : {}),
  }));
  const canCreate = user?.permissions.has('outputs.create');
  return <div className="out-page">
    <OutputHeader title="Tra cứu sản lượng" subtitle="Theo dõi sản lượng đã ghi nhận trong phạm vi được cấp."
      actions={canCreate && <><ButtonLink to={ROUTES.outputSources} variant="secondary">Tiếp nhận dữ liệu khu vực</ButtonLink>
        <ButtonLink to={ROUTES.outputCreate}>Ghi nhận sản lượng</ButtonLink></>} />
    <Panel title="Bộ lọc tra cứu">
      <RequestState error={options.error} retry={options.retry} />
      <form onSubmit={event => { event.preventDefault(); setApplied({ ...draft }); setPage(1); data.retry(); }}>
        <div className="out-grid out-grid--three">
          <ChoiceField label="Khách hàng" value={draft.customerId} choices={customers} all="Tất cả khách hàng" onChange={id => change('customerId', id)} />
          <ChoiceField label="Hợp đồng" value={draft.contractId} choices={contracts.filter(x => !draft.customerId || x.customerId === draft.customerId).map(x => ({ id: x.id, label: x.code }))}
            all="Tất cả hợp đồng" onChange={id => change('contractId', id)} />
          <ChoiceField label="Loại dịch vụ" value={draft.serviceId} choices={options.result?.services ?? []} all="Tất cả dịch vụ" onChange={id => change('serviceId', id)} />
          <ChoiceField label="Khu vực" value={draft.areaId} choices={options.result?.areas ?? []} all="Tất cả khu vực" onChange={id => change('areaId', id)} />
          <div className="out-grid out-grid--two">
            <label>Từ ngày<input type="date" value={draft.from} max={draft.to || undefined} onChange={e => change('from', e.target.value)} /></label>
            <label>Đến ngày<input type="date" value={draft.to} min={draft.from || undefined} onChange={e => change('to', e.target.value)} /></label>
          </div>
          <ChoiceField label="Trạng thái khóa kỳ" value={draft.status} choices={[{ id: 'Open', label: 'Chưa khóa' }, { id: 'Locked', label: 'Đã khóa' }]}
            all="Tất cả trạng thái" onChange={id => change('status', id)} />
        </div>
        <div className="out-actions out-actions--right"><Button variant="secondary" onClick={() => { setDraft(filters); setApplied(filters); setPage(1); }}>Xóa bộ lọc</Button><Button type="submit">Tra cứu</Button></div>
      </form>
    </Panel>
    <RequestState {...data} />
    {!data.pending && !data.error && data.result && <Panel title={`${data.result.total} bản ghi`}>
      {data.result.items.length ? <OutputTable lines={data.result.items} /> : <p>Không có bản ghi phù hợp với bộ lọc.</p>}
      {data.result.total > 20 && <div className="out-actions out-actions--right">
        <Button variant="secondary" disabled={page < 2} onClick={() => setPage(page - 1)}>Trang trước</Button>
        <span>Trang {page}</span>
        <Button variant="secondary" disabled={page * 20 >= data.result.total} onClick={() => setPage(page + 1)}>Trang sau</Button>
      </div>}
    </Panel>}
  </div>;
}
