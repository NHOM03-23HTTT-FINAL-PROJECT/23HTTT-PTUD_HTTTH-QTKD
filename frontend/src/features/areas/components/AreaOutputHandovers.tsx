import { useEffect, useId, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { AreaAccessDenied } from './AreaRecordTabs';
import { formatFileSize } from '@/components/file-upload/FileUploadField';
import { InputField } from '@/components/form/InputField';
import { SelectField } from '@/components/form/SelectField';
import { TextAreaField } from '@/components/form/TextAreaField';
import { Icon } from '@/components/icon/Icon';
import { StatusBadge, type BadgeTone } from '@/components/status-badge/StatusBadge';
import { ROUTES } from '@/constants/routes';
import { ApiError } from '@/features/contracts/api/contractHttp';
import { outputsApi } from '@/features/outputs/api/outputsApi';
import type { AreaHandoverOptions, AreaSource } from '@/features/outputs/types/output';
import { outputMessage } from '@/features/outputs/utils/outputErrors';
import { formatPeriod, outputDate, outputQuantity } from '@/features/outputs/utils/outputFormat';
import type { Area } from '../types/area';
import { handoverOutlook } from '../utils/handoverProgress';

const RECEIPT: Record<'pending' | 'received' | 'revised', { label: string; tone: BadgeTone }> = {
  pending: { label: 'Chờ tiếp nhận', tone: 'info' },
  received: { label: 'Đã tiếp nhận', tone: 'success' },
  revised: { label: 'Có phiên bản mới chờ tiếp nhận', tone: 'warning' },
};

const NO_ID = '00000000-0000-0000-0000-000000000000';

type ListState = { status: 'loading' } | { status: 'error' } | { status: 'forbidden' } | { status: 'ok'; rows: AreaSource[] };
/** undefined: đang xem danh sách; null: bàn giao mới; AreaSource: xác nhận lại dòng đó. */
type Editing = AreaSource | null | undefined;

function receipt(source: AreaSource) {
  if (source.receivedRevision == null) return RECEIPT.pending;
  return source.receivedRevision === source.revision ? RECEIPT.received : RECEIPT.revised;
}

/** Ngày thực hiện theo giờ Việt Nam (yyyy-MM-dd). */
function localDate(utc: string) {
  return new Date(new Date(utc).getTime() + 7 * 3_600_000).toISOString().slice(0, 10);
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
      .catch(() => current && setManages(false));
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
    return <AreaAccessDenied description="Bạn chưa được cấp quyền xem bàn giao sản lượng." />;

  const rows = state.status === 'ok' ? state.rows : [];
  if (editing !== undefined)
    return (
      <HandoverForm
        key={editing?.id ?? 'new'}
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
                  <th scope="col" className="area-output-qty">Đã bàn giao / dự kiến</th>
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
                    <td className="area-output-qty">
                      {source.expectedQuantity == null
                        ? `${outputQuantity(source.handedOverQuantity ?? source.quantity, source.unit)} / Chưa có`
                        : `${outputQuantity(source.handedOverQuantity ?? source.quantity, null)} / ${outputQuantity(source.expectedQuantity, source.unit)}`}
                    </td>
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

type Failure =
  | { kind: 'fields'; count: number }
  | { kind: 'duplicate'; source?: AreaSource; areaId?: string; areaCode?: string; reference: string; contract: string; period: string }
  | { kind: 'locked'; periodId?: string; contract: string; period: string }
  | { kind: 'stale' }
  | { kind: 'other'; message: string };

function HandoverForm({ area, previous, rows, onCancel, onOpenExisting, onReload, onDone }: {
  area: Area;
  previous: AreaSource | null;
  rows: AreaSource[];
  onCancel: () => void;
  onOpenExisting: (source: AreaSource) => void;
  onReload: () => void;
  onDone: (source: AreaSource) => void;
}) {
  const fileId = useId();
  const [options, setOptions] = useState<AreaHandoverOptions | null>(null);
  const [optionsFailed, setOptionsFailed] = useState(false);
  const [contractId, setContractId] = useState(previous?.contractId ?? '');
  const [serviceId, setServiceId] = useState(previous?.serviceId ?? '');
  const [quantity, setQuantity] = useState(previous ? String(previous.quantity) : '');
  const [unit, setUnit] = useState(previous?.unit ?? '');
  const [date, setDate] = useState(previous ? localDate(previous.performedAt) : '');
  const [reference, setReference] = useState(previous?.reference ?? '');
  const [areaCode, setAreaCode] = useState(previous?.areaCode ?? area.code);
  const [areaName, setAreaName] = useState(previous?.areaName ?? area.name);
  const [reason, setReason] = useState('');
  const [file, setFile] = useState<File | null>(null);
  const [confirmed, setConfirmed] = useState(false);
  const [busy, setBusy] = useState(false);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});
  const [failure, setFailure] = useState<Failure | null>(null);

  useEffect(() => {
    let current = true;
    outputsApi.handoverOptions(area.id)
      .then((result) => current && setOptions(result))
      .catch(() => current && setOptionsFailed(true));
    return () => {
      current = false;
    };
  }, [area.id]);

  const contracts = options?.contracts ?? [];
  const contractLabel = (id: string) => {
    const contract = contracts.find((c) => c.id === id);
    return contract ? contract.code : previous?.contractCode ?? '';
  };
  const services = options?.services.filter((s) => s.contractIds.includes(contractId)) ?? [];
  const units = [...new Set([services.find((s) => s.id === serviceId)?.unit, unit].filter((value): value is string => !!value))];
  const progress = options?.progress?.find((p) => p.contractId === contractId && p.serviceId === serviceId);
  const outlook = handoverOutlook(progress, previous?.quantity ?? null, quantity === '' ? null : Number(quantity));

  async function submit(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setFailure(null);
    setFieldErrors({});
    try {
      const source = await outputsApi.handOver(area.id, {
        contractId: contractId || NO_ID, serviceId: serviceId || NO_ID, quantity: (quantity === '' ? null : Number(quantity)) as number, unit,
        performedAt: date ? `${date}T00:00:00+07:00` : '0001-01-01T00:00:00Z',
        reference, areaCode, areaName, confirmed, revision: previous?.revision, reason: previous ? reason : undefined,
      }, file, previous?.id);
      onDone(source);
    } catch (error) {
      if (!(error instanceof ApiError)) {
        setFailure({ kind: 'other', message: 'Không thể lưu bàn giao. Chưa có phiên bản và tập tin nào được lưu; vui lòng thử lại.' });
        return;
      }
      const fields = (error.details.fieldErrors ?? {}) as Record<string, string>;
      setFieldErrors(fields);
      const period = typeof error.details.period === 'string' ? formatPeriod(error.details.period) : '';
      if (error.code === 'OUTPUT_SOURCE_REFERENCE_EXISTS') {
        setFailure({
          kind: 'duplicate',
          source: rows.find((r) => r.id === error.details.sourceId),
          areaId: typeof error.details.areaId === 'string' ? error.details.areaId : undefined,
          areaCode: typeof error.details.areaCode === 'string' ? error.details.areaCode : undefined,
          reference: reference.trim(),
          contract: contractLabel(contractId),
          period,
        });
      } else if (error.code === 'OUTPUT_LOCKED') {
        setFailure({
          kind: 'locked',
          periodId: typeof error.details.periodId === 'string' ? error.details.periodId : undefined,
          contract: contractLabel(contractId),
          period,
        });
      } else if (error.code === 'OUTPUT_STALE') setFailure({ kind: 'stale' });
      else if (Object.keys(fields).length > 0) setFailure({ kind: 'fields', count: Object.keys(fields).length });
      else setFailure({ kind: 'other', message: outputMessage(error.code) });
    } finally {
      setBusy(false);
    }
  }

  const fieldCount = Object.keys(fieldErrors).length;

  return (
    <>
      {failure?.kind === 'locked' && (
        <Alert tone="warning" title={`Kỳ ${failure.period} của ${failure.contract} đã khóa`}
          action={failure.periodId && <Link className="alert__link" to={ROUTES.outputUnlockForm(failure.periodId)}>Lập đề nghị mở khóa</Link>}>
          Không thể bàn giao sản lượng vào kỳ đã khóa. Lập đề nghị mở khóa đặc biệt nếu cần điều chỉnh.
        </Alert>
      )}
      {failure?.kind === 'duplicate' && (
        <Alert tone="danger" title={`Kiểm tra lại ${fieldCount} thông tin`}
          action={failure.source ? (
            <button type="button" className="alert__link" onClick={() => onOpenExisting(failure.source!)}>Mở dòng {failure.source.reference}</button>
          ) : failure.areaId && (
            <Link className="alert__link" to={`${ROUTES.areaDetail(failure.areaId)}?tab=ban-giao`}>Mở bàn giao tại {failure.areaCode}</Link>
          )}>
          Số chứng từ {failure.reference} đã được bàn giao cho {failure.contract} kỳ {failure.period} – dùng "Xác nhận lại" ở dòng hiện có.
        </Alert>
      )}
      {failure?.kind === 'fields' && (
        <Alert tone="danger" title={`Kiểm tra lại ${failure.count} thông tin`}>Sửa các trường được đánh dấu rồi bàn giao lại.</Alert>
      )}
      {failure?.kind === 'stale' && (
        <Alert tone="warning" title="Dữ liệu đã thay đổi"
          action={<button type="button" className="alert__link" onClick={onReload}>Tải lại danh sách</button>}>
          Dòng này đã có phiên bản mới hơn. Tải lại danh sách rồi xác nhận lại trên phiên bản mới nhất.
        </Alert>
      )}
      {failure?.kind === 'other' && <Alert tone="danger" title="Không thể bàn giao">{failure.message}</Alert>}

      <form className="area-card" onSubmit={submit} noValidate>
        <div className="area-card__heading">
          <h2>{previous ? 'Bàn giao phiên bản xác nhận lại' : 'Bàn giao dữ liệu đã đối soát'}</h2>
          <p>
            {previous
              ? `${previous.reference} · ${previous.contractCode} · kỳ ${formatPeriod(previous.billingPeriod)} · phiên bản hiện tại v${previous.revision}`
              : 'Chỉ hợp đồng Đã ký hoặc Có hiệu lực có hạng mục tại khu vực'}
          </p>
        </div>
        {optionsFailed && <Alert tone="danger" title="Không tải được danh sách hợp đồng và dịch vụ">Đóng biểu mẫu rồi thử lại.</Alert>}

        <fieldset className="area-form__grid area-handover-form" disabled={busy || !options}>
          {previous ? (
            <InputField label="Hợp đồng" required disabled value={`${previous.contractCode} · ${previous.customer}`} trailing={<Icon name="lock" size={16} />} />
          ) : (
            <SelectField label="Hợp đồng" required placeholder="Chọn hợp đồng" value={contractId} onChange={(id) => {
              setContractId(id);
              setServiceId('');
              setUnit('');
            }} error={fieldErrors.contractId}
              options={contracts.map((c) => ({ value: c.id, label: `${c.code} · ${c.customer}` }))} />
          )}
          <SelectField label="Dịch vụ" required placeholder="Chọn dịch vụ" value={serviceId} disabled={!contractId} error={fieldErrors.serviceId}
            onChange={(id) => {
              setServiceId(id);
              setUnit(services.find((s) => s.id === id)?.unit ?? '');
            }}
            options={services.map((s) => ({ value: s.id, label: s.label }))} />
          {contractId && serviceId && options && (
            <div className="area-handover-progress area-handover-form__wide" aria-live="polite">
              <span><small>Dự kiến theo hợp đồng</small><strong>{outlook.expected == null ? 'Chưa có' : outputQuantity(outlook.expected, unit)}</strong></span>
              <span><small>Đã bàn giao{previous ? ' (không tính chứng từ này)' : ''}</small><strong>{outputQuantity(outlook.handedOver, unit)}</strong></span>
              <span><small>Còn lại</small><strong>{outlook.remaining == null ? '—' : outputQuantity(outlook.remaining, unit)}</strong></span>
            </div>
          )}
          {outlook.exceeds && outlook.expected != null && (
            <div className="area-handover-form__wide">
              <Alert tone="warning" title="Vượt số lượng dự kiến của hợp đồng">
                Sau lần bàn giao này, tổng đã bàn giao là {outputQuantity(outlook.after, unit)}, vượt dự kiến {outputQuantity(outlook.expected, unit)}
                {' '}({outputQuantity(outlook.after - outlook.expected, unit)}). Kiểm tra lại chứng từ trước khi xác nhận; vẫn có thể bàn giao nếu số liệu đúng.
              </Alert>
            </div>
          )}
          <InputField label="Số lượng" required type="number" min="0" step="0.0001" value={quantity} error={fieldErrors.quantity}
            onChange={(e) => setQuantity(e.target.value)} />
          <SelectField label="Đơn vị tính" required placeholder="Chọn đơn vị tính" value={unit} onChange={setUnit} error={fieldErrors.unit}
            options={units.map((u) => ({ value: u, label: u }))} />
          <InputField label="Ngày thực hiện" required type="date" value={date} error={fieldErrors.performedAt} onChange={(e) => setDate(e.target.value)} />
          <InputField label="Số chứng từ" required maxLength={120} value={reference} disabled={!!previous} error={fieldErrors.reference}
            trailing={previous ? <Icon name="lock" size={16} /> : undefined} onChange={(e) => setReference(e.target.value)} />
          <InputField label="Mã khu vực khi phát sinh" required maxLength={50} value={areaCode} error={fieldErrors.areaCode}
            onChange={(e) => setAreaCode(e.target.value)} />
          <InputField label="Tên khu vực khi phát sinh" required maxLength={200} value={areaName} error={fieldErrors.areaName}
            onChange={(e) => setAreaName(e.target.value)} />
          {previous && (
            <div className="area-handover-form__wide">
              <TextAreaField label="Lý do xác nhận lại" required maxLength={1000} value={reason}
                error={fieldErrors.reason} onChange={(e) => setReason(e.target.value)} />
            </div>
          )}
          <div className="area-handover-file area-handover-form__wide">
            <Icon name="file" />
            <span className="area-handover-file__name">
              <strong>{file ? file.name : 'Chưa chọn chứng từ đã ký'}</strong>
              <small>{file ? `Chứng từ có chữ ký · ${formatFileSize(file.size)}` : 'PDF, Office hoặc ảnh, tối đa 20 MB'}</small>
            </span>
            <input id={fileId} className="visually-hidden" type="file" accept=".pdf,.doc,.docx,.xls,.xlsx,.jpg,.jpeg,.png"
              onChange={(e) => {
                setFile(e.target.files?.[0] ?? null);
                e.target.value = '';
              }} />
            <label htmlFor={fileId} className="btn btn--secondary">{file ? 'Chọn tệp khác' : 'Chọn tệp'}</label>
          </div>
          {fieldErrors.file && <p className="area-inline-error area-handover-form__wide" role="alert">{fieldErrors.file}</p>}
          <label className="area-report-filter__check area-handover-form__wide">
            <input type="checkbox" checked={confirmed} onChange={(e) => setConfirmed(e.target.checked)} />
            Tôi đã đối soát số liệu với nhật ký khai thác và chứng từ gốc, ký xác nhận phiên bản này.
          </label>
          {fieldErrors.confirmed && <p className="area-inline-error area-handover-form__wide" role="alert">{fieldErrors.confirmed}</p>}
        </fieldset>

        <div className="area-card__actions area-handover-form__actions">
          <Button variant="secondary" disabled={busy} onClick={onCancel}>Hủy</Button>
          <Button type="submit" disabled={busy || !options}>{busy ? 'Đang bàn giao…' : 'Xác nhận bàn giao'}</Button>
        </div>
      </form>
    </>
  );
}
