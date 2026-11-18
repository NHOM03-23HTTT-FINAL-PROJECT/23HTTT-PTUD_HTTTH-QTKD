import { ButtonLink } from '@/components/button/Button';
import { ROUTES } from '@/constants/routes';
import { outputsApi } from '../api/outputsApi';
import { EntryTabs } from '../components/OutputEntryTabs';
import { OutputHeader, Panel, RequestState } from '../components/OutputLayout';
import { useOutputRequest } from '../hooks/useOutputRequest';

export function OutputAreaSourcePage() {
  const source = useOutputRequest(outputsApi.sources);
  return <div className="out-page">
    <OutputHeader title="Tiếp nhận dữ liệu khu vực" trail="Tiếp nhận dữ liệu khu vực"
      subtitle="Chọn bản ghi đã xác nhận theo ARE-05 để ghi nhận vào kỳ sản lượng."
      actions={<ButtonLink to={ROUTES.outputs} variant="secondary">Về danh sách</ButtonLink>} />
    <EntryTabs sources />
    <Panel title="Nguồn dữ liệu khu vực">
      <RequestState {...source} />
      {!source.pending && !source.error && source.result?.length === 0 && <p>Chưa có nguồn khu vực đã xác nhận trong phạm vi phụ trách.</p>}
    </Panel>
  </div>;
}
