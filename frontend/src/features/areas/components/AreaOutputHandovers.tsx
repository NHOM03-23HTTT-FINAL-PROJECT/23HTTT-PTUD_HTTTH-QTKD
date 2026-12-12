import { useEffect, useState } from 'react';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { outputsApi } from '@/features/outputs/api/outputsApi';
import type { AreaSource } from '@/features/outputs/types/output';
import { outputMessage } from '@/features/outputs/utils/outputErrors';
import { formatPeriod, outputDate, outputQuantity } from '@/features/outputs/utils/outputFormat';
import type { Area } from '../types/area';
import { AreaHandoverForm } from './AreaHandoverForm';

const RECEIPT: Record<'pending' | 'received' | 'revised', { label: string; tone: BadgeTone }> = {
  pending: { label: 'Chờ tiếp nhận', tone: 'info' },
  received: { label: 'Đã tiếp nhận', tone: 'success' },
  revised: { label: 'Có phiên bản mới chờ tiếp nhận', tone: 'warning' },
};

type ListState = { status: 'loading' } | { status: 'error' } | { status: 'forbidden' } | { status: 'ok'; rows: AreaSource[] };
/** undefined: đang xem danh sách; null: bàn giao mới; AreaSource: xác nhận lại dòng đó. */
type Editing = AreaSource | null | undefined;

function receipt(source: AreaSource) {
  if (source.receivedRevision == null) return RECEIPT.pending;
  return source.receivedRevision === source.revision ? RECEIPT.received : RECEIPT.revised;
}

export function AreaOutputHandovers({ area, canHandOver: isManager }: { area: Area; canHandOver: boolean }) {
  const [state, setState] = useState<ListState>({ status: 'loading' });
  const [manages, setManages] = useState<boolean | null>(null);
  const [attempt, setAttempt] = useState(0);
  const [editing, setEditing] = useState<Editing>();
  const [saved, setSaved] = useState<AreaSource | null>(null);
  const [downloadError, setDownloadError] = useState('');

  useEffect(() => {
    let current = true;
    setState({ status: 'loading' });
    outputsApi.handovers(area.id)
      .then((rows) => current && setState({ status: 'ok', rows }))
      .catch((error) => current && setState({ status: error instanceof ApiError && error.status === 403 ? 'forbidden' : 'error' }));
    return () => {
      current = false;
    };
  }, [area.id, attempt]);

  // Chỉ Trưởng phòng quản lý phòng được phân công tại khu vực mới bàn giao; máy chủ trả 404/403 với người khác.
  useEffect(() => {
    if (!isManager) return;
    let current = true;
    outputsApi.handoverOptions(area.id)
      .then(() => current && setManages(true))
      .catch((error) => current && setManages(!(error instanceof ApiError && (error.status === 404 || error.status === 403))));
    return () => {
      current = false;
    };
  }, [area.id, isManager]);
  const canHandOver = isManager && manages === true;

  function download(source: AreaSource, revision = source.revision) {
    setDownloadError('');
    outputsApi.downloadSource({ ...source, revision }, area.id).catch((error) => setDownloadError(error instanceof ApiError ? outputMessage(error.code) : 'Không tải được chứng từ.'));
  }

  function open(next: AreaSource | null) {
    setSaved(null);
    setEditing(next);
  }

  if (state.status === 'forbidden')
    return <Alert tone="warning" title="Bạn không có quyền xem bàn giao sản lượng">Các thẻ thông tin khác của khu vực vẫn sử dụng được.</Alert>;

  const rows = state.status === 'ok' ? state.rows : [];
  if (editing !== undefined)
    return (
      <AreaHandoverForm
        area={area}
        previous={editing}
        rows={rows}
        onCancel={() => setEditing(undefined)}
        onOpenExisting={(source) => setEditing(source)}
        onReload={() => {
          setEditing(undefined);
          setAttempt((n) => n + 1);
        }}
        onDone={(source) => {
          setEditing(undefined);
          setSaved(source);
          setAttempt((n) => n + 1);
        }}
      />
    );

  return (
    <>
      {saved && (
        <Alert tone="success" title="Đã bàn giao sản lượng">
          {saved.reference} · {outputQuantity(saved.quantity, saved.unit)} · kỳ {formatPeriod(saved.billingPeriod)} đang chờ Nhân viên Khai thác phụ trách hợp đồng tiếp nhận.
        </Alert>
      )}
      {downloadError && <Alert tone="danger" title="Không tải được chứng từ">{downloadError}</Alert>}
      {isManager && manages === false && (
        <Alert tone="info" title="Bạn chỉ xem được bàn giao của khu vực này">
          Khu vực chưa có nhân sự thuộc phòng của bạn được phân công phụ trách. Phân công nhân sự ở thẻ "Nhân sự phụ trách" để bàn giao sản lượng.
        </Alert>
      )}
      <section className="area-card">
        <div className="area-card__heading-row">
          <div className="area-card__heading">
            <h2>Bàn giao sản lượng khu vực</h2>
            <p>Phiên bản bàn giao mới nhất · chứng từ của mọi phiên bản đều được giữ</p>
          </div>
          {canHandOver && <Button disabled={state.status !== 'ok'} onClick={() => open(null)}>Bàn giao sản lượng</Button>}
        </div>

        {state.status === 'loading' && <p className="area-loading">Đang tải danh sách bàn giao…</p>}
        {state.status === 'error' && (
          <Alert tone="danger" title="Không tải được danh sách bàn giao"
            action={<button type="button" className="alert__link" onClick={() => setAttempt((n) => n + 1)}>Tải lại</button>} />
        )}
        {state.status === 'ok' && rows.length === 0 && (
          <Alert tone="info" title="Khu vực chưa có sản lượng được bàn giao">
            {canHandOver ? 'Chọn "Bàn giao sản lượng" khi đã có biên bản hoặc chứng từ gốc đã ký.' : 'Danh sách sẽ hiển thị khi Trưởng phòng Khai thác bàn giao.'}
          </Alert>
        )}
        {rows.length > 0 && (
          <div className="lookup-table__wrap">
            <table className="lookup-table lookup-table--static">
              <thead>
                <tr>
                  <th scope="col">Số chứng từ</th>
                  <th scope="col">Hợp đồng · khách hàng</th>
                  <th scope="col">Dịch vụ</th>
                  <th scope="col" className="area-output-qty">Số lượng</th>
                  <th scope="col">Kỳ</th>
                  <th scope="col">PB</th>
                  <th scope="col">Xác nhận</th>
                  <th scope="col">Tình trạng tiếp nhận</th>
                  {canHandOver && <th scope="col"><span className="visually-hidden">Thao tác</span></th>}
                </tr>
              </thead>
              <tbody>
                {rows.map((source) => (
                  <tr key={source.id}>
                    <td>
                      <button type="button" className="area-link-button" title={`Tải chứng từ ${source.evidenceName}`} onClick={() => download(source)}>
                        {source.reference}
                      </button>
                    </td>
                    <td>{source.contractCode} · {source.customer}</td>
                    <td>{source.service}</td>
                    <td className="area-output-qty">{outputQuantity(source.quantity, source.unit)}</td>
                    <td>{formatPeriod(source.billingPeriod)}</td>
                    <td>
                      <span className="lookup-table__stack">
                        <span>v{source.revision}</span>
                        {Array.from({ length: source.revision - 1 }, (_, i) => i + 1).map((revision) => (
                          <button key={revision} type="button" className="area-link-button area-link-button--small" onClick={() => download(source, revision)}>
                            Tải v{revision}
                          </button>
                        ))}
                      </span>
                    </td>
                    <td>{source.confirmedBy} · {outputDate(source.confirmedAt)}</td>
                    <td>
                      <span className="lookup-table__stack lookup-table__stack--badges">
                        <StatusBadge {...receipt(source)} />
                        {source.locked && <small>Kỳ đã khóa</small>}
                      </span>
                    </td>
                    {canHandOver && (
                      <td>
                        {!source.locked && (
                          <button type="button" className="area-filters__reset" onClick={() => open(source)}>Xác nhận lại</button>
                        )}
                      </td>
                    )}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </>
  );
}
