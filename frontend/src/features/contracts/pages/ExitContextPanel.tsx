import { useEffect, useState, type ReactNode } from 'react';
import { Button } from '@/components/button/Button';
import { Dialog } from '@/components/feedback/Dialog';
import { formatDate, formatMoney } from '@/utils/format';
import { contractExitApi, type ExitContext, type ExitKind, type ExitStage } from '../api/contractExitApi';
import { statusLabel } from './ExitResultFields';
import { ADJUSTMENT_LABELS } from '../utils/documentPresentation';

type Guide = { documents: string[]; checks: string[]; confirm: string[] };

/** What each department reviews and the conditions the system enforces before it may confirm. */
export const REVIEW_GUIDE: Record<ExitStage, Record<ExitKind, Guide>> = {
  legal: {
    cancellation: {
      documents: ['Hợp đồng gốc và các phụ lục đã ký', 'Văn bản đề nghị hủy của khách hàng (nếu có)'],
      checks: ['Điều khoản về hủy ngang, phí hủy, phạt vi phạm, bồi thường', 'Bên đề nghị hủy và bên vi phạm (nếu có)', 'Căn cứ miễn trừ (bất khả kháng…) nếu có'],
      confirm: ['Đã ghi điều khoản áp dụng (hoặc “Chưa có điều khoản”)', 'Đã chọn loại nghĩa vụ và bên chịu nghĩa vụ', 'Đã ghi căn cứ tính hoặc phương án đề xuất', 'Có miễn trừ thì phải ghi căn cứ miễn trừ'],
    },
    termination: {
      documents: ['Hợp đồng gốc và các phụ lục đã ký', 'Văn bản đề nghị chấm dứt, biên bản làm việc (nếu có)'],
      checks: ['Điều khoản chấm dứt trước hạn, thời hạn báo trước', 'Phí chấm dứt, phạt vi phạm, bồi thường', 'Bên đề nghị, bên vi phạm, căn cứ miễn trừ'],
      confirm: ['Đã ghi điều khoản áp dụng (hoặc “Chưa có điều khoản”)', 'Đã chọn loại nghĩa vụ và bên chịu nghĩa vụ', 'Đã ghi căn cứ tính hoặc phương án đề xuất', 'Có miễn trừ thì phải ghi căn cứ miễn trừ'],
    },
  },
  operations: {
    cancellation: {
      documents: ['Chứng từ chi phí đã phát sinh (hóa đơn, phiếu điều động…)'],
      checks: ['Chi phí chuẩn bị vận hành từ ngày ký hợp đồng đến ngày hủy', 'Hợp đồng chưa có sản lượng ghi nhận'],
      confirm: ['Hợp đồng đã có phiên ký hoàn tất (để xác định ngày ký)', 'Mỗi khoản chi phí có nội dung, số tiền, ngày phát sinh và chứng từ', 'Ngày phát sinh từ ngày ký đến ngày hủy và không sau hôm nay', 'Hoặc chọn “Không phát sinh chi phí vận hành”'],
    },
    termination: {
      documents: ['Bảng giá đang áp dụng', 'Các kỳ sản lượng và trạng thái khóa'],
      checks: ['Ngày ngừng cung cấp dịch vụ', 'Sản lượng đến ngày ngừng dịch vụ đã khóa đủ hay chưa', 'Phương án quyết toán phần còn lại'],
      confirm: ['Ngày ngừng dịch vụ từ ngày bắt đầu hợp đồng đến ngày chấm dứt', '“Đã chốt toàn bộ”: các kỳ có sản lượng của những tháng đã qua (tính đến tháng ngừng) đã khóa; phần từ đầu tháng hiện tại đến ngày ngừng tính theo bảng giá khi quyết toán', '“Không phát sinh”: chưa có sản lượng ghi nhận đến ngày ngừng', '“Quyết toán bổ sung”: có hạn (không trước ngày ngừng) và bên phụ trách'],
    },
  },
  accounting: {
    cancellation: {
      documents: ['Kết quả Pháp chế (nghĩa vụ) và Khai thác (chi phí đã tập hợp)', 'Chứng từ thanh toán/hoàn cọc liên quan'],
      checks: ['Phí hủy ngang, phạt, bồi thường phải thu', 'Tiền cọc, khoản hoàn trả phải trả'],
      confirm: ['Pháp chế và Khai thác đã xác nhận, căn cứ chưa thay đổi', 'Mỗi khoản có loại, chiều thu/trả, số tiền (đồng, số nguyên), căn cứ; số tiền > 0 thì có hạn thanh toán', 'Hoàn cọc/hoàn tiền luôn là phải trả', 'Hoặc chọn “Không phát sinh” kèm căn cứ'],
    },
    termination: {
      documents: ['Bảng thanh toán, kỳ sản lượng, bảng giá của hợp đồng', 'Kết quả Pháp chế và Khai thác', 'Chứng từ đối soát công nợ'],
      checks: ['Từng bảng thanh toán: đã thanh toán, còn phải thu, chờ quyết toán bổ sung hay không áp dụng', 'Từng kỳ sản lượng đến ngày ngừng dịch vụ', 'Công nợ khác, phí chấm dứt, phạt, bồi thường, hoàn cọc'],
      confirm: ['Pháp chế và Khai thác đã xác nhận; kỳ sản lượng vẫn khóa như lúc Khai thác chốt', 'Mọi bảng và kỳ đều được phân loại kèm căn cứ', '“Còn phải thu” chỉ cho bảng đã duyệt/ký/phát hành, số tiền không vượt giá trị bảng, có chứng từ', 'Không tính đồng thời bảng gốc và bảng điều chỉnh', 'Công nợ khác > 0: có chiều, căn cứ và chứng từ'],
    },
  },
};

export function ReviewGuide({ stage, kind }: { stage: ExitStage; kind: ExitKind }) {
  const guide = REVIEW_GUIDE[stage][kind];
  return <details className="contract-content-readonly" open>
    <summary><strong>Danh sách cần rà soát và điều kiện xác nhận</strong></summary>
    <p><strong>Hồ sơ, tài liệu cần xem</strong></p><ul>{guide.documents.map(item => <li key={item}>{item}</li>)}</ul>
    <p><strong>Nội dung rà soát</strong></p><ul>{guide.checks.map(item => <li key={item}>{item}</li>)}</ul>
    <p><strong>Điều kiện để xác nhận</strong></p><ul>{guide.confirm.map(item => <li key={item}>{item}</li>)}</ul>
  </details>;
}

const day = (value?: string | null) => value ? formatDate(value) : '…';

type Row = { label: string; value: ReactNode };
type Detail = { title: string; rows: Row[]; table?: { headers: string[]; rows: ReactNode[][] } };

const number = (value: number) => value.toLocaleString('vi-VN');

function adjustments(value?: string | null) {
  try { return (JSON.parse(value ?? '[]') as string[]).map(code => ADJUSTMENT_LABELS[code as keyof typeof ADJUSTMENT_LABELS] ?? code).join(', '); }
  catch { return ''; }
}

function Item({ label, value, onOpen }: { label: string; value: ReactNode; onOpen: () => void }) {
  return <button type="button" className="exit-side-item" onClick={onOpen}>
    <span className="side-card__label">{label}</span><span className="side-card__value">{value}</span>
  </button>;
}

export function ExitContextPanel({ code, version, onError, view = 'all' }: {
  code: string; version: number; onError: (error: unknown) => void; view?: 'all' | 'records' | 'files';
}) {
  const [context, setContext] = useState<ExitContext>();
  const [detail, setDetail] = useState<Detail | null>(null);
  const [failed, setFailed] = useState(false);
  useEffect(() => {
    const controller = new AbortController();
    setFailed(false);
    contractExitApi.context(code, controller.signal).then(value => { if (!controller.signal.aborted) setContext(value); })
      .catch(cause => { if (!controller.signal.aborted) { setFailed(true); onError(cause); } });
    return () => controller.abort();
  }, [code, version, onError]);
  if (!context) return failed ? null : <section className="side-card"><p role="status">Đang tải thông tin hợp đồng…</p></section>;
  const { contract } = context;
  const files = <section className="side-card"><h2 className="exit-side-subtitle">Tài liệu hợp đồng và phụ lục ({context.attachments.length})</h2>
    {!context.attachments.length && <p>Chưa có tài liệu.</p>}
    <div className="exit-file-list">{context.attachments.map(file => <button key={file.id} type="button" title={file.name}
      onClick={() => void contractExitApi.contractFile(code, file).catch(onError)}><span>{file.name}</span><small>{file.source} · {day(file.uploadedAt.slice(0, 10))}</small></button>)}</div>
  </section>;
  if (view === 'files') return files;
  return <>
    <section className="side-card"><h2 className="side-card__title">Hợp đồng gốc</h2>
      <Item label={contract.code} value={`${statusLabel(contract.status)} · ${day(contract.startDate)} – ${day(contract.endDate)}`} onOpen={() => setDetail({
        title: `Hợp đồng ${contract.code}`, rows: [
          { label: 'Tên hợp đồng', value: contract.title },
          { label: 'Trạng thái', value: statusLabel(contract.status) },
          { label: 'Hiệu lực', value: `${day(contract.startDate)} – ${day(contract.endDate)}` },
          { label: 'Giá trị', value: typeof contract.contractValue === 'number' ? formatMoney(contract.contractValue) : '—' },
          { label: 'Điều khoản thanh toán', value: contract.paymentTerms || '—' },
        ] })} />
      <h3 className="exit-side-subtitle">Phụ lục đã ký ({context.appendices.length})</h3>
      {!context.appendices.length && <p>Chưa có phụ lục đã ký.</p>}
      {context.appendices.map(item => <Item key={item.code} label={`${item.code} · ${item.title}`}
        value={`${statusLabel(item.status)}${item.effectiveFrom ? ` · từ ${day(item.effectiveFrom)}` : ''}${item.applicableUntil ? ` đến ${day(item.applicableUntil)}` : ''}`}
        onOpen={() => setDetail({ title: `Phụ lục ${item.code}`, rows: [
          { label: 'Tên phụ lục', value: item.title },
          { label: 'Trạng thái', value: statusLabel(item.status) },
          { label: 'Loại điều chỉnh', value: adjustments(item.adjustmentTypes) || '—' },
          { label: 'Áp dụng', value: `${day(item.effectiveFrom)}${item.applicableUntil ? ` – ${day(item.applicableUntil)}` : ''}` },
          ...(item.newContractEndDate ? [{ label: 'Ngày kết thúc hợp đồng mới', value: day(item.newContractEndDate) }] : []),
          { label: 'Lý do', value: item.reason || '—' },
        ] })} />)}
    </section>
    {view === 'all' && files}
    {context.priceLists && <section className="side-card"><h2 className="side-card__title">Bảng giá đã duyệt ({context.priceLists.length})</h2>
      {!context.priceLists.length && <p>Chưa có bảng giá đã duyệt.</p>}
      {context.priceLists.map(item => <Item key={`${item.code}-${item.versionNo}`} label={`${item.code} · v${item.versionNo}`}
        value={`${statusLabel(item.status)} · ${day(item.effectiveFrom)} – ${day(item.effectiveTo)}`}
        onOpen={() => setDetail({ title: `Bảng giá ${item.code} · v${item.versionNo}`, rows: [
          { label: 'Trạng thái', value: statusLabel(item.status) },
          { label: 'Hiệu lực', value: `${day(item.effectiveFrom)} – ${day(item.effectiveTo)}` },
        ], table: { headers: ['Dịch vụ', 'Khu vực', 'Đơn vị', 'Đơn giá', 'Thuế'], rows: (item.lines ?? []).map(line =>
          [line.service, line.area ?? '—', line.unit, formatMoney(line.unitPrice), `${number(line.taxRate)}%`]) } })} />)}
    </section>}
    {context.volumePeriods && <section className="side-card"><h2 className="side-card__title">Kỳ sản lượng đã xác nhận ({context.volumePeriods.length})</h2>
      {!context.volumePeriods.length && <p>Chưa có kỳ sản lượng đã xác nhận.</p>}
      {context.volumePeriods.map(item => <Item key={item.billingPeriod} label={`Kỳ ${item.billingPeriod}`} value={`${statusLabel(item.status)} · ${item.lineCount} dòng`}
        onOpen={() => setDetail({ title: `Kỳ sản lượng ${item.billingPeriod}`, rows: [
          { label: 'Trạng thái', value: statusLabel(item.status) },
          { label: 'Số dòng ghi nhận', value: number(item.lineCount) },
        ], table: { headers: ['Dịch vụ', 'Khu vực', 'Sản lượng', 'Đơn vị'], rows: (item.lines ?? []).map(line =>
          [line.service, line.area ?? '—', number(line.quantity), line.unit ?? '—']) } })} />)}
    </section>}
    {context.statements && <section className="side-card"><h2 className="side-card__title">Bảng thanh toán đã duyệt ({context.statements.length})</h2>
      {!context.statements.length && <p>Chưa có bảng thanh toán đã duyệt.</p>}
      {context.statements.map((item, index) => <Item key={index} label={`Kỳ ${item.billingPeriod}${item.revision ? ' · điều chỉnh' : ''}`}
        value={`${statusLabel(item.status)} · ${formatMoney(item.totalAmount)}`}
        onOpen={() => setDetail({ title: `Bảng thanh toán kỳ ${item.billingPeriod}${item.revision ? ' (điều chỉnh)' : ''}`, rows: [
          { label: 'Trạng thái', value: statusLabel(item.status) },
          { label: 'Tiền trước thuế', value: typeof item.subtotal === 'number' ? formatMoney(item.subtotal) : '—' },
          { label: 'Thuế', value: typeof item.taxAmount === 'number' ? formatMoney(item.taxAmount) : '—' },
          { label: 'Tổng cộng', value: formatMoney(item.totalAmount) },
        ], table: { headers: ['Dịch vụ', 'Sản lượng', 'Đơn giá', 'Thành tiền'], rows: (item.lines ?? []).map(line =>
          [line.service, number(line.quantity), formatMoney(line.unitPrice), formatMoney(line.amount)]) } })} />)}
    </section>}
    {detail && <Dialog title={detail.title} tone="info" width={720} onClose={() => setDetail(null)}
      actions={<Button variant="secondary" onClick={() => setDetail(null)}>Đóng</Button>}>
      <dl className="contract-summary">{detail.rows.map(row => <div key={row.label}><dt>{row.label}</dt><dd>{row.value}</dd></div>)}</dl>
      {detail.table && (detail.table.rows.length ? <div className="exit-detail-table"><table>
        <thead><tr>{detail.table.headers.map(header => <th key={header}>{header}</th>)}</tr></thead>
        <tbody>{detail.table.rows.map((cells, index) => <tr key={index}>{cells.map((cell, column) => <td key={column}>{cell}</td>)}</tr>)}</tbody>
      </table></div> : <p>Không có dòng chi tiết.</p>)}
    </Dialog>}
  </>;
}
