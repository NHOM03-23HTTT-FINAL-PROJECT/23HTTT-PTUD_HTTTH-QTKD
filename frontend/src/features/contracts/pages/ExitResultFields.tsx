import { useEffect } from 'react';
import { Alert } from '@/components/feedback/Alert';
import { Button } from '@/components/button/Button';
import { DataTable, type Column } from '@/components/data-table/DataTable';
import { InputField } from '@/components/form/InputField';
import { MultiSelectField, SelectField, type SelectOption } from '@/components/form/SelectField';
import { formatDate, formatMoney, todayIso } from '@/utils/format';
import { ROUTES } from '@/constants/routes';
import { Link } from 'react-router-dom';
import type { ExitBasis, ExitCase, ExitKind, ExitStage } from '../api/contractExitApi';
import { ContractSection, Summary } from '../components/ContractFormParts';

export type ExitResult = Record<string, unknown>;
/** Lỗi theo từng ô (khóa = đường dẫn trường) và lỗi chung không gắn với ô nào. */
export type ExitCheck = { fields: Record<string, string>; general: string[] };
type Props = {
  record: ExitCase; stage: ExitStage; result: ExitResult; onChange: (result: ExitResult) => void; basis?: ExitBasis;
  disabled: boolean; errors?: Record<string, string>; onUploadDebtProof?: (file: File) => Promise<void>;
};

function object(value: unknown): ExitResult {
  return value && typeof value === 'object' && !Array.isArray(value) ? value as ExitResult : {};
}
function list(value: unknown): ExitResult[] {
  return Array.isArray(value) ? value.map(object) : [];
}
function valueOf(value: unknown): string {
  if (typeof value === 'string' || typeof value === 'number') return String(value);
  return '';
}
function shown(value: unknown): string { return valueOf(value) || '—'; }
function money(value: unknown): string { return typeof value === 'number' ? formatMoney(value) : '—'; }
function isAmount(value: unknown): value is number { return typeof value === 'number' && Number.isInteger(value) && value >= 0 && value <= 999999999999999; }
function isIsoDate(value: string): boolean {
  return /^\d{4}-\d{2}-\d{2}$/.test(value) && Number.isFinite(Date.parse(value)) &&
    new Date(value).toISOString().slice(0, 10) === value;
}
/** Giữ giá trị cũ (nhập tự do trước đây) để vẫn hiển thị được khi không thuộc danh sách chọn. */
function withSaved(options: SelectOption[], value: unknown): SelectOption[] {
  const saved = valueOf(value);
  return saved && !options.some(option => option.value === saved) ? [...options, { value: saved, label: saved }] : options;
}
function labelOf(options: SelectOption[], value: unknown): string {
  return options.find(option => option.value === value)?.label ?? shown(value);
}

const responsibleOptions = [{ value: 'customer', label: 'Khách hàng' }, { value: 'company', label: 'Doanh nghiệp' }];
const partyOptions = [
  { value: 'customer', label: 'Khách hàng' }, { value: 'company', label: 'Doanh nghiệp' },
  { value: 'both', label: 'Cả hai bên' }, { value: 'none', label: 'Không bên nào' },
];
const sideOptions = [{ value: 'receivable', label: 'Phải thu khách hàng' }, { value: 'payable', label: 'Phải trả khách hàng' }];
export function obligationOptions(kind: ExitKind): SelectOption[] {
  return [
    kind === 'cancellation' ? { value: 'cancellation-fee', label: 'Phí hủy ngang' } : { value: 'termination-fee', label: 'Phí chấm dứt trước hạn' },
    { value: 'penalty', label: 'Phạt vi phạm' },
    { value: 'compensation', label: 'Bồi thường thiệt hại' },
    { value: 'minimum-commitment', label: 'Nghĩa vụ sản lượng/dịch vụ cam kết chưa thực hiện' },
    { value: 'preparation-cost', label: 'Chi phí chuẩn bị không thu hồi được' },
    { value: 'exemption', label: 'Miễn trừ trách nhiệm' },
    { value: 'none', label: 'Không phát sinh nghĩa vụ' },
  ];
}
const LEGAL_KEYS = ['clause', 'violatingParty', 'responsibleParty', 'obligation', 'calculationBasis', 'paymentDeadline', 'exemption', 'exemptionAttachmentId'];
/** Clauses/obligations recorded by Legal; an older single-entry result counts as one. */
export function legalItems(result: ExitResult): ExitResult[] {
  if (Array.isArray(result.items)) return result.items.map(item => object(item));
  return LEGAL_KEYS.some(key => result[key] !== undefined) ? [Object.fromEntries(LEGAL_KEYS.map(key => [key, result[key]]))] : [{}];
}
function obligationCodes(value: unknown): string[] {
  if (Array.isArray(value)) return value.filter((item): item is string => typeof item === 'string');
  return valueOf(value).trim() ? [valueOf(value)] : [];
}
function chargeKinds(kind: ExitKind): SelectOption[] {
  return [
    kind === 'cancellation' ? { value: 'cancellation-fee', label: 'Phí hủy ngang' } : { value: 'termination-fee', label: 'Phí chấm dứt trước hạn' },
    { value: 'penalty', label: 'Phạt vi phạm' },
    { value: 'compensation', label: 'Bồi thường thiệt hại' },
    { value: 'minimum-commitment', label: 'Nghĩa vụ cam kết chưa thực hiện' },
    { value: 'preparation-cost', label: 'Chi phí chuẩn bị theo căn cứ Pháp lý' },
    { value: 'deposit', label: 'Hoàn/đối trừ tiền đặt cọc, trả trước (phải trả)' },
    { value: 'refund', label: 'Hoàn lại tiền cho khách hàng (phải trả)' },
    { value: 'other', label: 'Khoản khác' },
  ];
}
const payableOnly = (kind: unknown) => kind === 'deposit' || kind === 'refund';
const volumeOptions = [
  { value: 'none', label: 'Không phát sinh dịch vụ/sản lượng' },
  { value: 'settled', label: 'Đã chốt toàn bộ sản lượng thực tế' },
  { value: 'supplemental', label: 'Chưa chốt đủ — sẽ quyết toán bổ sung' },
];
const volumeHints: Record<string, string> = {
  none: 'Chọn khi hợp đồng chưa cung cấp dịch vụ đến ngày ngừng. Hệ thống từ chối nếu đã có sản lượng ghi nhận.',
  settled: 'Sản lượng của các tháng đã qua (đến tháng ngừng) đã khóa; phần từ đầu tháng hiện tại đến ngày ngừng tính theo bảng giá khi quyết toán. Cần đối soát lại số thực tế sau ngày ngừng thì chọn “Sẽ quyết toán bổ sung”.',
  supplemental: 'Chọn khi còn sản lượng chưa khóa hoặc ngày ngừng dịch vụ chưa đến. Cần nhập hạn và bên phụ trách quyết toán bổ sung.',
};
const sourceStatus: Record<string, string> = { Effective: 'Đang áp dụng', Superseded: 'Đã thay thế', Active: 'Đang hiệu lực', Expired: 'Hết hạn', Terminated: 'Đã chấm dứt', UnderReview: 'Đang duyệt', RevisionRequested: 'Cần chỉnh sửa', Paid: 'Đã thanh toán', Draft: 'Nháp', Calculated: 'Đã tính', Reconciled: 'Đã đối soát', Submitted: 'Chờ duyệt', Approved: 'Đã duyệt', Signing: 'Đang ký', Signed: 'Đã ký', Issued: 'Đã phát hành', Rejected: 'Từ chối', Revision: 'Cần chỉnh sửa', Cancelled: 'Đã hủy', Locked: 'Đã khóa', Open: 'Đang mở', SubmittedForReview: 'Chờ rà soát' };
/** Last fully closed month before the given ISO date, as yyyy-MM. */
function closedMonth(today: string) {
  const [year, month] = today.split('-').map(Number);
  return month === 1 ? `${year - 1}-12` : `${year}-${String(month - 1).padStart(2, '0')}`;
}

export function statusLabel(value: unknown): string { return value === 'Confirmed' ? 'Đã xác nhận' : sourceStatus[valueOf(value)] ?? shown(value); }
function activityAt(data: ExitResult, stop: string): boolean {
  return Array.isArray(data.volumeActivityDates)
    ? data.volumeActivityDates.some(date => typeof date !== 'string' || !isIsoDate(date) || date <= stop)
    : data.hasVolumeActivity !== false;
}
function unbilledIds(data: ExitResult): string[] {
  return Array.isArray(data.unbilledPeriodIds) ? data.unbilledPeriodIds.map(valueOf) : [];
}
function costTotal(result: ExitResult): number {
  return result.noCosts === true ? 0 : list(result.costs).reduce((sum, row) => sum + (isAmount(row.amount) ? row.amount : 0), 0);
}

/** Giá trị khởi tạo cho mỗi bước, để các trường hiển nhiên không phải nhập lại. */
export function initialResult(stage: ExitStage, record: ExitCase): ExitResult {
  if (stage === 'operations' && record.kind === 'termination') return { stopServiceOn: record.effectiveOn };
  if (stage === 'accounting' && record.kind === 'termination') return { selectedStatements: [], settleUnbilled: false, outstandingDebt: 0 };
  return {};
}

export function checkResult(stage: ExitStage, record: ExitCase, result: ExitResult, basis: ExitBasis | undefined, note: string): ExitCheck {
  const fields: Record<string, string> = {};
  const general: string[] = [];
  const need = (condition: boolean, key: string, message: string) => { if (condition && !fields[key]) fields[key] = message; };
  need(!note.trim(), 'note', 'Nhập nhận xét và kết luận.');
  need(note.length > 4000, 'note', 'Tối đa 4.000 ký tự.');
  if (!basis) general.push('Căn cứ xác nhận chưa tải xong. Bấm “Tải lại căn cứ” rồi thử lại.');
  else if (!basis.canConfirm) general.push(...(basis.issues.length ? basis.issues : ['Căn cứ hiện tại chưa cho phép xác nhận.']));
  const data = object(basis?.data);

  if (stage === 'legal') legalItems(result).forEach((item, index) => {
    const key = (name: string) => `items.${index}.${name}`;
    need(!valueOf(item.clause).trim(), key('clause'), 'Nhập điều khoản áp dụng, hoặc ghi “Chưa có điều khoản”.');
    need(!valueOf(item.responsibleParty), key('responsibleParty'), 'Chọn bên chịu nghĩa vụ.');
    const obligations = obligationCodes(item.obligation);
    need(!obligations.length, key('obligation'), 'Chọn ít nhất một loại nghĩa vụ.');
    need(!valueOf(item.calculationBasis).trim(), key('calculationBasis'), 'Nhập căn cứ tính hoặc phương án đề xuất.');
    need(obligations.includes('exemption') && !valueOf(item.exemption).trim(), key('exemption'), 'Nhập căn cứ miễn trừ.');
    if (obligations.some(code => code === 'minimum-commitment' || code === 'preparation-cost')) {
      const preparations = list(object(record.tasks.find(task => task.stage === 'operations')?.result).preparationItems);
      const refs = Array.isArray(item.preparationItemIds) ? item.preparationItemIds : [];
      need(obligations.includes('minimum-commitment') && obligations.includes('preparation-cost'), key('obligation'), 'Tách cam kết tối thiểu và chi phí chuẩn bị thành hai mục Pháp lý riêng.');
      const category = obligations.includes('minimum-commitment') ? 'committed-volume' : 'preparation-cost';
      need(refs.length === 0 || refs.some(id => !preparations.some(row => row.id === id && row.category === category)), key('preparationItemIds'), 'Chọn hạng mục Khai thác đúng nhóm nghĩa vụ. Nếu chưa có, yêu cầu bộ phận bổ sung trước.');
    }
  });

  if (stage === 'operations' && record.kind === 'termination') {
    const stop = valueOf(result.stopServiceOn);
    need(stop !== record.effectiveOn, 'stopServiceOn', 'Ngày chấm dứt toàn bộ phải trùng ngày hiệu lực hồ sơ. Thay đổi một phần dịch vụ thực hiện bằng phụ lục.');
    const disposition = valueOf(result.volumeDisposition);
    need(!volumeOptions.some(option => option.value === disposition), 'volumeDisposition', 'Chọn phương án xử lý sản lượng.');
    need(!valueOf(result.settlementBasis).trim(), 'settlementBasis', 'Nhập căn cứ và phạm vi xác nhận.');
    if (disposition === 'supplemental') {
      const deadline = valueOf(result.supplementalDeadline);
      need(!isIsoDate(deadline) || isIsoDate(stop) && deadline < stop, 'supplementalDeadline', 'Hạn không được trước ngày ngừng dịch vụ.');
      need(!responsibleOptions.some(row => row.value === result.supplementalResponsible), 'supplementalResponsible', 'Chọn bên phụ trách.');
    }
    if (disposition === 'none' && basis && isIsoDate(stop) && activityAt(data, stop))
      need(true, 'volumeDisposition', 'Đã có sản lượng ghi nhận đến ngày ngừng dịch vụ — chọn “Đã chốt toàn bộ” hoặc “Sẽ quyết toán bổ sung”.');
    if (disposition === 'settled' && basis && isIsoDate(stop)) {
      const today = valueOf(data.today);
      const cutoff = isIsoDate(today) && stop > today ? closedMonth(today) : stop.slice(0, 7);
      const open = list(data.volumePeriods).filter(period => valueOf(period.billingPeriod) <= cutoff &&
        period.status !== 'Locked' && Number(period.lineCount ?? 1) > 0);
      if (open.length) need(true, 'volumeDisposition', `Kỳ ${open.map(period => valueOf(period.billingPeriod)).join(', ')} còn sản lượng chưa khóa — khóa các kỳ này hoặc chọn “Sẽ quyết toán bổ sung”.`);
    }
  }

  if (stage === 'operations') {
    need(result.preparationReviewed !== true, 'preparationReviewed', 'Xác nhận đã rà soát cam kết và chi phí chuẩn bị, kể cả khi không có sản lượng thực tế.');
    const ids = new Set<string>();
    list(result.preparationItems).forEach((row, index) => {
      const key = `preparationItems.${index}`;
      need(!valueOf(row.id) || ids.has(valueOf(row.id)), `${key}.description`, 'Mã hạng mục bị trùng hoặc thiếu; tạo lại hạng mục.');
      ids.add(valueOf(row.id));
      need(!valueOf(row.description).trim(), `${key}.description`, 'Nhập cam kết hoặc nguồn lực đã chuẩn bị.');
      need(!['committed-volume', 'preparation-cost'].includes(valueOf(row.category)), `${key}.category`, 'Chọn nhóm hạng mục.');
      need(!isIsoDate(valueOf(row.scheduledOn)), `${key}.scheduledOn`, 'Chọn ngày dự kiến thực hiện cam kết.');
      need(row.category === 'committed-volume' && (typeof row.quantity !== 'number' || !Number.isFinite(row.quantity) || row.quantity < 0), `${key}.quantity`, 'Nhập sản lượng cam kết không âm.');
      need(row.category === 'committed-volume' && !valueOf(row.unit).trim(), `${key}.unit`, 'Nhập đơn vị sản lượng cam kết.');
      const hasReference = row.grossAmount != null || row.recoverableAmount != null;
      need(hasReference && !isAmount(row.grossAmount), `${key}.grossAmount`, 'Khi có giá trị tham chiếu, nhập đủ giá trị trước thu hồi và phần thu hồi; để trống cả hai nếu chưa xác định.');
      need(hasReference && (!isAmount(row.recoverableAmount) || Number(row.recoverableAmount) > Number(row.grossAmount)), `${key}.recoverableAmount`, 'Phần thu hồi/tái sử dụng không vượt giá trị tham chiếu; để trống cả hai nếu chưa xác định.');
    });
  }

  if (stage === 'operations' && record.kind === 'cancellation' && result.noCosts !== true) {
    const costs = list(result.costs);
    if (!costs.length) general.push('Thêm ít nhất một khoản chi phí, hoặc chọn “Không phát sinh chi phí vận hành”.');
    costs.forEach((row, index) => {
      need(!valueOf(row.description).trim(), `costs.${index}.description`, 'Nhập nội dung chi phí.');
      need(!isAmount(row.amount), `costs.${index}.amount`, 'Nhập số tiền không âm.');
      const date = valueOf(row.date);
      need(!isIsoDate(date) || date < valueOf(record.signedOn) || date > record.effectiveOn || date > todayIso(), `costs.${index}.date`,
        `Từ ngày ký ${record.signedOn ? formatDate(record.signedOn) : ''} đến ngày hủy, không sau hôm nay.`);
      need(!valueOf(row.attachmentId), `costs.${index}.attachmentId`, 'Chọn chứng từ.');
    });
  }

  if (stage === 'accounting') {
    if (record.kind === 'termination') {
      const selected = list(result.selectedStatements);
      for (const [sourceKey, resultKey, idKey] of [['statements', 'statementResolutions', 'statementId'], ['periods', 'periodResolutions', 'volumePeriodId']]) {
        for (const source of list(data[sourceKey])) {
          const id = valueOf(source[idKey]);
          const row = list(result[resultKey]).find(item => item[idKey] === id);
          const key = `${resultKey}.${id}`;
          need(!row || !['completed', 'payable', 'supplemental', 'excluded'].includes(valueOf(row.disposition)), `${key}.disposition`, 'Chọn cách xử lý.');
          need(!valueOf(row?.basis).trim(), `${key}.basis`, 'Nhập căn cứ đối soát hoặc lý do.');
          if (row?.disposition === 'supplemental') {
            need(!isIsoDate(valueOf(row.deadline)) || valueOf(row.deadline) < record.effectiveOn, `${key}.deadline`, `Không trước ${formatDate(record.effectiveOn)}.`);
            need(!responsibleOptions.some(item => item.value === row.responsible), `${key}.responsible`, 'Chọn bên phụ trách.');
          }
          if (sourceKey === 'statements' && row?.disposition === 'payable') {
            const chosen = selected.find(item => item.statementId === id);
            need(!isAmount(chosen?.amount) || isAmount(source.totalAmount) && Number(chosen?.amount) > source.totalAmount, `${key}.amount`,
              `Nhập số tiền không âm, tối đa ${money(source.totalAmount)}.`);
            need(!valueOf(chosen?.attachmentId), `${key}.attachmentId`, 'Chọn chứng từ đối soát.');
          }
        }
      }
      const statements = new Map(list(data.statements).map(row => [valueOf(row.statementId), row]));
      const families = new Set<string>();
      for (const row of selected) {
        let id = valueOf(row.statementId);
        const visited = new Set<string>();
        while (statements.has(id) && valueOf(statements.get(id)?.originalStatementId) && !visited.has(id)) {
          visited.add(id);
          id = valueOf(statements.get(id)?.originalStatementId);
        }
        if (families.has(id)) general.push('Không thể tính đồng thời bảng thanh toán gốc và bảng điều chỉnh của nó. Chỉ để một bảng ở “Còn phải thu”.');
        families.add(id);
      }
      if (result.settleUnbilled === true && typeof data.unbilledTotal !== 'number')
        general.push('Chưa tính được tiền sản lượng chưa lập bảng (thiếu bản khóa hoặc đơn giá). Bỏ chọn tính tự động và phân loại các kỳ là “Chờ quyết toán bổ sung”.');
      const debt = result.outstandingDebt;
      need(!isAmount(debt), 'outstandingDebt', 'Nhập số không âm; ghi 0 nếu không còn công nợ khác.');
      if (isAmount(debt) && debt > 0) {
        need(!['receivable', 'payable'].includes(valueOf(result.debtSide)), 'debtSide', 'Chọn chiều công nợ.');
        need(!valueOf(result.debtAttachmentId), 'debtAttachmentId', 'Chọn chứng từ đối chiếu.');
        need(!valueOf(result.additionalDebtBasis).trim(), 'additionalDebtBasis', 'Nhập căn cứ công nợ khác.');
      }
    }
    if (result.noCharges === true) need(!valueOf(result.noChargesBasis).trim(), 'noChargesBasis', 'Nhập căn cứ không phát sinh.');
    else {
      const charges = list(result.charges);
      if (!charges.length) general.push('Thêm ít nhất một khoản phí/phạt/bồi thường, hoặc chọn “Không phát sinh phí, phạt hoặc nghĩa vụ khác”.');
      const kinds = chargeKinds(record.kind);
      charges.forEach((row, index) => {
        need(!kinds.some(item => item.value === row.kind), `charges.${index}.kind`, 'Chọn loại nghĩa vụ.');
        need(!['receivable', 'payable'].includes(valueOf(row.side)), `charges.${index}.side`, 'Chọn phải thu hay phải trả.');
        need(!isAmount(row.amount), `charges.${index}.amount`, 'Nhập số tiền không âm.');
        need(!valueOf(row.basis).trim(), `charges.${index}.basis`, 'Nhập căn cứ tính.');
        if (['minimum-commitment', 'preparation-cost'].includes(valueOf(row.kind))) {
          const legal = legalItems(object(record.tasks.find(task => task.stage === 'legal')?.result));
          const position = row.legalItemIndex;
          need(typeof position !== 'number' || !Number.isInteger(position) || !legal[position] || !obligationCodes(legal[position]?.obligation).includes(valueOf(row.kind)), `charges.${index}.legalItemIndex`, 'Chọn mục Pháp lý đã xác nhận đúng loại nghĩa vụ.');
        }
        need(Number(row.amount) > 0 && !isIsoDate(valueOf(row.dueOn)), `charges.${index}.dueOn`, 'Nhập hạn thanh toán.');
        need(isIsoDate(valueOf(row.dueOn)) && valueOf(row.dueOn) < record.requestedOn, `charges.${index}.dueOn`, `Không trước ngày đề nghị ${formatDate(record.requestedOn)}.`);
      });
    }
  }
  return { fields, general: [...new Set(general)] };
}

const STAGE_LABEL: Record<ExitStage, string> = { legal: 'Pháp chế', operations: 'Khai thác', accounting: 'Kế toán' };
const dispositionLabel: Record<string, string> = {
  completed: 'Đã hoàn tất', payable: 'Còn phải thu', supplemental: 'Chờ quyết toán bổ sung', excluded: 'Không áp dụng',
};

/** Kết quả đã xác nhận của từng phòng, hiển thị trên hồ sơ cho mọi người xem. */
export function ConfirmedResults({ kind, rows }: { kind: ExitKind; rows: { stage: ExitStage; note?: string | null; result: unknown; confirmedAt?: string | null }[] }) {
  if (!rows.length) return null;
  return <ContractSection title="Kết quả các phòng đã xác nhận">
    {rows.map(row => {
      const result = object(row.result);
      return <div className="contract-content-readonly" key={row.stage}>
        <strong>{STAGE_LABEL[row.stage]}{row.confirmedAt ? ` · ${formatDate(row.confirmedAt.slice(0, 10))}` : ''}</strong>
        {row.note ? <p>{row.note}</p> : null}
        {row.stage === 'legal' && legalItems(result).map((item, index, all) => <dl className="contract-summary" key={index}>
          {all.length > 1 && <Summary label="Mục" value={`Điều khoản/nghĩa vụ ${index + 1}`} />}
          <Summary label="Điều khoản" value={shown(item.clause)} />
          <Summary label="Bên vi phạm" value={labelOf(partyOptions, item.violatingParty)} />
          <Summary label="Bên chịu nghĩa vụ" value={labelOf(partyOptions, item.responsibleParty)} />
          <Summary label="Loại nghĩa vụ" value={obligationCodes(item.obligation).map(code => labelOf(obligationOptions(kind), code)).join(', ') || '—'} />
          <Summary label="Căn cứ tính" value={shown(item.calculationBasis)} />
          {valueOf(item.exemption) && <Summary label="Căn cứ miễn trừ" value={shown(item.exemption)} />}
          {valueOf(item.paymentDeadline) && <Summary label="Hạn thanh toán" value={isIsoDate(valueOf(item.paymentDeadline)) ? formatDate(valueOf(item.paymentDeadline)) : shown(item.paymentDeadline)} />}
        </dl>)}
        {row.stage === 'operations' && (result.volumeDisposition ? <dl className="contract-summary">
          <Summary label="Ngày chấm dứt toàn bộ hợp đồng" value={result.stopServiceOn ? formatDate(shown(result.stopServiceOn)) : '—'} />
          <Summary label="Phương án sản lượng" value={labelOf(volumeOptions, result.volumeDisposition)} />
          <Summary label="Phạm vi xác nhận" value={shown(result.settlementBasis)} />
          {result.volumeDisposition === 'supplemental' && <>
            <Summary label="Hạn quyết toán bổ sung" value={result.supplementalDeadline ? formatDate(shown(result.supplementalDeadline)) : '—'} />
            <Summary label="Bên phụ trách" value={labelOf(responsibleOptions, result.supplementalResponsible)} />
          </>}
        </dl> : result.noCosts === true ? <p>Không phát sinh chi phí vận hành.</p> : <>
          <BasisTable rows={list(result.costs)} columns={[
            { key: 'description', header: 'Chi phí vận hành', render: cost => shown(cost.description) },
            { key: 'date', header: 'Ngày phát sinh', render: cost => cost.date ? formatDate(shown(cost.date)) : '—' },
            { key: 'amount', header: 'Số tiền', align: 'end', render: cost => money(cost.amount) },
          ]} />
          <p><strong>Tổng chi phí đã tập hợp: {formatMoney(costTotal(result))}</strong></p>
        </>)}
        {row.stage === 'operations' && result.preparationReviewed === true && <>
          <p>Đã rà soát cam kết và nguồn lực chuẩn bị. {list(result.preparationItems).length === 0 ? 'Không ghi nhận hạng mục còn lại.' : 'Các giá trị sau là tham chiếu, chưa phải số tiền khách hàng có nghĩa vụ thanh toán.'}</p>
          {list(result.preparationItems).length > 0 && <BasisTable rows={list(result.preparationItems)} columns={[
            { key: 'description', header: 'Hạng mục', render: item => shown(item.description) },
            { key: 'category', header: 'Nhóm', render: item => item.category === 'committed-volume' ? 'Cam kết chưa thực hiện' : 'Nguồn lực/chi phí chuẩn bị' },
            { key: 'scheduledOn', header: 'Ngày thực hiện dự kiến', render: item => item.scheduledOn ? formatDate(shown(item.scheduledOn)) : '—' },
            { key: 'grossAmount', header: 'Giá trị tham chiếu', render: item => isAmount(item.grossAmount) ? money(item.grossAmount) : 'Chưa xác định' },
            { key: 'recoverableAmount', header: 'Thu hồi/tái sử dụng', render: item => isAmount(item.recoverableAmount) ? money(item.recoverableAmount) : 'Chưa xác định' },
          ]} />}
        </>}
        {row.stage === 'accounting' && <>
          {[...list(result.periodResolutions).map(item => ({ ...item, label: 'Kỳ sản lượng' })), ...list(result.statementResolutions).map(item => ({ ...item, label: 'Bảng thanh toán' }))].length > 0 &&
            <BasisTable rows={[...list(result.periodResolutions).map(item => ({ ...item, label: 'Kỳ sản lượng' })), ...list(result.statementResolutions).map(item => ({ ...item, label: 'Bảng thanh toán' }))]} columns={[
              { key: 'label', header: 'Khoản', render: item => shown(item.label) },
              { key: 'disposition', header: 'Cách xử lý', render: item => dispositionLabel[valueOf(item.disposition)] ?? shown(item.disposition) },
              { key: 'basis', header: 'Căn cứ', render: item => shown(item.basis) },
            ]} />}
          {result.noCharges === true ? <p>Không phát sinh phí, phạt: {shown(result.noChargesBasis)}</p> : <BasisTable rows={list(result.charges)} columns={[
            { key: 'kind', header: 'Loại', render: item => labelOf(chargeKinds(kind), item.kind) },
            { key: 'side', header: 'Chiều', render: item => labelOf(sideOptions, item.side) },
            { key: 'amount', header: 'Số tiền', align: 'end', render: item => money(item.amount) },
            { key: 'dueOn', header: 'Hạn thanh toán', render: item => item.dueOn ? formatDate(shown(item.dueOn)) : '—' },
            { key: 'basis', header: 'Căn cứ', render: item => shown(item.basis) },
          ]} />}
          {typeof result.outstandingDebt === 'number' && result.outstandingDebt > 0 &&
            <p>Công nợ khác: {money(result.outstandingDebt)} ({labelOf(sideOptions, result.debtSide)}) — {shown(result.additionalDebtBasis)}</p>}
          <dl className="contract-summary">
            <Summary label="Tổng phải thu" value={money(result.totalReceivable)} />
            <Summary label="Tổng phải trả" value={money(result.totalPayable)} />
          </dl>
        </>}
      </div>;
    })}
  </ContractSection>;
}

function BasisTable({ rows, columns }: { rows: ExitResult[]; columns: Column<ExitResult>[] }) {
  if (!rows.length) return <p className="side-card__subtitle">Chưa có dòng dữ liệu.</p>;
  return <div className="contract-service-wrap"><DataTable rows={rows} columns={columns} rowKey={row =>
    valueOf(row.id) || valueOf(row.priceLineId) + valueOf(object(row.volume).id) || String(rows.indexOf(row))} /></div>;
}

function BasisSummary({ stage, data }: { stage: ExitStage; data: ExitResult }) {
  if (stage === 'legal') {
    const contract = object(data.contract);
    const appendices = list(data.appendices);
    return <ContractSection title="Căn cứ hợp đồng và phụ lục">
      {contract.content ? <details><summary>Nội dung hợp đồng gốc</summary><div className="contract-content-readonly">{shown(contract.content)}</div></details> : null}
      {contract.paymentTerms ? <p>Điều khoản thanh toán: {shown(contract.paymentTerms)}</p> : null}
      {appendices.length > 0 && <ul>{appendices.map((row, index) => <li key={valueOf(row.code) || index}>
        <details><summary>{shown(row.code || row.contractCode)} · {shown(row.title)}</summary>
          <div className="contract-content-readonly">{shown(row.termsAfter || row.content || row.reason)}</div>
        </details>
      </li>)}</ul>}
    </ContractSection>;
  }
  if (stage === 'operations' && !data.billingPeriod) return null;
  const columns: Column<ExitResult>[] = stage === 'operations' ? [
    { key: 'service', header: 'Dịch vụ', render: row => shown(row.service) },
    { key: 'area', header: 'Khu vực', render: row => shown(row.areaName) },
    { key: 'unit', header: 'Đơn vị', render: row => shown(row.unit) },
    { key: 'quantity', header: 'Sản lượng', align: 'end', render: row => shown(row.quantity) },
  ] : [
    { key: 'service', header: 'Dịch vụ', render: row => shown(object(row.volume).service) },
    { key: 'quantity', header: 'Sản lượng', render: row => shown(object(row.volume).quantity) },
    { key: 'unitPrice', header: 'Đơn giá', align: 'end', render: row => money(row.unitPrice) },
    { key: 'tax', header: 'Thuế', align: 'end', render: row => money(row.tax) },
    { key: 'total', header: 'Tổng tiền', align: 'end', render: row => money(row.total) },
    { key: 'billed', header: 'Bảng thanh toán', render: row => row.alreadyBilled ? 'Đã có trong bảng (không tính tự động)' : 'Chưa lập' },
  ];
  return <>
    {data.billingPeriod ? <ContractSection title={stage === 'operations' ? 'Kỳ sản lượng cuối' : 'Sản lượng và tiền đến ngày ngừng dịch vụ'}>
      <dl className="contract-summary">
        <Summary label="Kỳ cuối" value={shown(data.billingPeriod)} />
        <Summary label="Phiên bản đã khóa" value={shown(data.lockedRevision)} />
        {stage === 'accounting' && <Summary label="Tiền sản lượng chưa lập bảng thanh toán" value={money(data.unbilledTotal)} />}
      </dl>
      {stage === 'operations' && <Link to={ROUTES.outputs}>Tra cứu sản lượng</Link>}
      <BasisTable rows={list(data.lines)} columns={columns} />
    </ContractSection> : null}
  </>;
}

const MAX_MONEY_DIGITS = 15;
/** Whole-dong amount: digits only, shown with thousand separators. */
function MoneyField({ label, value, onChange, required, disabled, error, hint }: {
  label: string; value: unknown; onChange: (value: number | null) => void; required?: boolean; disabled?: boolean; error?: string; hint?: string;
}) {
  const shownValue = typeof value === 'number' && Number.isFinite(value) ? value.toLocaleString('vi-VN') : '';
  return <InputField label={label} required={required} inputMode="numeric" autoComplete="off" value={shownValue} disabled={disabled} error={error}
    hint={hint ?? 'Số nguyên, đơn vị đồng.'} placeholder="0" onChange={event => {
      const digits = event.target.value.replace(/\D/g, '').slice(0, MAX_MONEY_DIGITS);
      onChange(digits === '' ? null : Number(digits));
    }} />;
}

/** One accounting charge per chargeable obligation the legal review confirmed. */
function chargesFromLegal(confirmation: ExitResult | undefined, kinds: SelectOption[]): ExitResult[] {
  if (!confirmation) return [];
  return legalItems(object(confirmation.result)).flatMap((item, index) => obligationCodes(item.obligation)
    .filter(code => kinds.some(option => option.value === code))
    .map(code => {
      const party = valueOf(item.responsibleParty);
      const basis = [valueOf(item.clause), valueOf(item.calculationBasis)].filter(Boolean).join(' — ').slice(0, 500);
      return { legalRef: `${index}:${code}`, legalItemIndex: index, kind: code, basis, ...(party === 'customer' ? { side: 'receivable' } : party === 'company' ? { side: 'payable' } : {}),
        ...(isIsoDate(valueOf(item.paymentDeadline)) ? { dueOn: valueOf(item.paymentDeadline) } : {}) };
    }));
}

export function ExitResultFields({ record, stage, result, onChange, basis, disabled, errors = {}, onUploadDebtProof }: Props) {
  const data = object(basis?.data);
  const kind = record.kind;
  const noActivityConfirmed = stage === 'accounting' && list(data.confirmations).some(item =>
    item.stage === 'operations' && object(item.result).volumeDisposition === 'none');
  const hasSupplemental = result.hasSupplementalSettlement === true || list(data.confirmations).some(item => object(item.result).volumeDisposition === 'supplemental') ||
    ['periodResolutions', 'statementResolutions'].some(key => list(result[key]).some(item => item.disposition === 'supplemental'));
  const change = (key: string, value: unknown) => onChange({ ...result, [key]: value });
  const files = (record.attachments ?? []).map(file => ({ value: file.id, label: file.name }));
  const fileHint = files.length ? undefined : 'Chưa có tài liệu. Tải lên ở mục “Tài liệu của hồ sơ” bên phải rồi chọn tại đây.';
  const text = (key: string, label: string, options: { required?: boolean; type?: 'text' | 'date'; hint?: string; min?: string; max?: string; maxLength?: number } = {}) =>
    <InputField key={key} label={label} required={options.required} type={options.type ?? 'text'} value={valueOf(result[key])} disabled={disabled}
      error={errors[key]} hint={options.hint} min={options.min} max={options.max} maxLength={options.type === 'date' ? undefined : options.maxLength ?? 500}
      onChange={event => change(key, event.target.value)} />;
  const select = (key: string, label: string, options: SelectOption[], required = true, placeholder = 'Chọn') =>
    <SelectField label={label} required={required} placeholder={placeholder} options={withSaved(options, result[key])}
      value={valueOf(result[key])} disabled={disabled} error={errors[key]} onChange={value => change(key, value)} />;
  const flag = (key: string, label: string, onToggle?: (checked: boolean) => void) => <label className="contract-switch">
    <input type="checkbox" checked={result[key] === true} disabled={disabled}
      onChange={event => onToggle ? onToggle(event.target.checked) : change(key, event.target.checked)} />{label}
  </label>;

  const rowsKey = stage === 'operations' ? 'costs' : 'charges';
  const rows = list(result[rowsKey]);
  const setRow = (index: number, patch: ExitResult) =>
    change(rowsKey, rows.map((row, position) => position === index ? { ...row, ...patch } : row));
  const selected = list(result.selectedStatements);
  const kinds = chargeKinds(kind);
  const preparation = list(result.preparationItems);
  const reviewedPreparation = list(object(record.tasks.find(task => task.stage === 'operations')?.result).preparationItems);
  const approvedLegal = legalItems(object(record.tasks.find(task => task.stage === 'legal')?.result));
  useEffect(() => {
    if (stage === 'operations' && kind === 'termination' && !disabled && result.stopServiceOn !== record.effectiveOn)
      onChange({ ...result, stopServiceOn: record.effectiveOn });
  }, [stage, kind, disabled, record.effectiveOn, result.stopServiceOn]);

  const debt = typeof result.outstandingDebt === 'number' ? result.outstandingDebt : null;
  const debtKnown = debt !== null && debt >= 0 && (debt === 0 || ['receivable', 'payable'].includes(valueOf(result.debtSide)));
  const chargesKnown = result.noCharges === true || rows.length > 0 && rows.every(row => isAmount(row.amount) && ['receivable', 'payable'].includes(valueOf(row.side)));
  const selectionKnown = selected.every(row => isAmount(row.amount));
  const canPreviewTotals = chargesKnown && (kind === 'cancellation' ||
    (selectionKnown && debtKnown && (!result.settleUnbilled || typeof data.unbilledTotal === 'number')));
  const chargeSum = (side: string) => result.noCharges === true ? 0 : rows.filter(row => row.side === side).reduce((sum, row) => sum + (Number(row.amount) || 0), 0);
  const previewReceivable = (result.settleUnbilled && typeof data.unbilledTotal === 'number' ? data.unbilledTotal : 0) +
    selected.reduce((sum, row) => sum + (isAmount(row.amount) ? row.amount : 0), 0) +
    (debt && result.debtSide !== 'payable' ? debt : 0) + chargeSum('receivable');
  const previewPayable = (debt && result.debtSide === 'payable' ? debt : 0) + chargeSum('payable');
  const operationsCost = list(data.confirmations).filter(item => item.stage === 'operations').map(item => object(item.result));
  const operationsPlan = operationsCost[0] ?? {};
  const legalCharges = chargesFromLegal(list(data.confirmations).find(item => item.stage === 'legal'), kinds);
  const missingLegal = legalCharges.filter(charge => !rows.some(row => row.legalRef === charge.legalRef));
  useEffect(() => {
    if (stage === 'accounting' && !disabled && result.charges === undefined && result.noCharges !== true && legalCharges.length)
      onChange({ ...result, charges: legalCharges });
  }, [stage, disabled, result, legalCharges, onChange]);

  function resolutions(sourceKey: 'statements' | 'periods') {
    const resultKey = sourceKey === 'statements' ? 'statementResolutions' : 'periodResolutions';
    const idKey = sourceKey === 'statements' ? 'statementId' : 'volumePeriodId';
    const saved = list(result[resultKey]);
    const source = list(data[sourceKey]);
    if (disabled) saved.forEach(row => { if (!source.some(item => item[idKey] === row[idKey])) source.push({ [idKey]: row[idKey] }); });
    if (!source.length) return null;
    const unbilled = unbilledIds(data);
    return <ContractSection title={sourceKey === 'statements' ? 'Bảng thanh toán của hợp đồng' : 'Kỳ sản lượng đến ngày ngừng dịch vụ'}>
      <p className="side-card__subtitle">{sourceKey === 'statements'
        ? 'Mỗi bảng thanh toán cần chọn một cách xử lý. Chỉ bảng đã duyệt/ký/phát hành mới chọn được “Còn phải thu — đưa vào số tiền chấm dứt”.'
        : 'Mỗi kỳ sản lượng cần chọn một cách xử lý. Kỳ có sản lượng chưa lập bảng thanh toán được tính tự động khi bật ô “Tính tiền sản lượng chưa lập bảng” bên dưới.'}</p>
      {source.map((item, index) => {
        const id = valueOf(item[idKey]);
        const row = saved.find(value => value[idKey] === id) ?? { [idKey]: id };
        const key = `${resultKey}.${id}`;
        const chosen = selected.find(value => value.statementId === id);
        const autoPayable = sourceKey === 'periods' && row.disposition === 'payable';
        const options = [
          { value: 'completed', label: 'Đã hoàn tất nghĩa vụ (đã thanh toán/đã đối trừ)' },
          ...(sourceKey === 'statements' && (item.canSelect === true || row.disposition === 'payable') ? [{ value: 'payable', label: 'Còn phải thu — đưa vào số tiền chấm dứt' }] : []),
          ...(autoPayable ? [{ value: 'payable', label: 'Tính tự động vào số tiền chấm dứt' }] : []),
          { value: 'supplemental', label: 'Chờ quyết toán bổ sung' },
          { value: 'excluded', label: 'Không áp dụng (ghi lý do)' },
        ];
        function update(patch: ExitResult) {
          const next = { ...row, ...patch };
          const resolutionsNext = [...saved.filter(value => value[idKey] !== id), next];
          if (sourceKey !== 'statements') return change(resultKey, resolutionsNext);
          let selectedNext = selected.filter(value => value.statementId !== id);
          if (next.disposition === 'payable')
            // The statement total is not evidence of its unpaid balance.
            selectedNext = [...selectedNext, { statementId: id, amount: null, ...chosen, basis: next.basis ?? '' }];
          onChange({ ...result, [resultKey]: resolutionsNext, selectedStatements: selectedNext });
        }
        const setChosen = (patch: ExitResult) => change('selectedStatements', selected.map(value => value.statementId === id ? { ...value, ...patch } : value));
        return <fieldset key={id} className="contract-grid">
          <legend>{sourceKey === 'statements' ? 'Bảng thanh toán' : 'Kỳ sản lượng'} {index + 1} · Kỳ {shown(item.billingPeriod)}
            {sourceKey === 'statements' && ` · ${money(item.totalAmount)} · ${statusLabel(item.status)}`}
            {sourceKey === 'periods' && unbilled.includes(id) && ' · có sản lượng chưa lập bảng'}</legend>
          <SelectField label="Cách xử lý" required placeholder="Chọn cách xử lý" options={options} value={valueOf(row.disposition)}
            disabled={disabled || autoPayable} error={errors[`${key}.disposition`]} onChange={value => update(value === 'supplemental' ? { disposition: value, deadline: valueOf(row.deadline) || valueOf(operationsPlan.supplementalDeadline), responsible: valueOf(row.responsible) || valueOf(operationsPlan.supplementalResponsible) } : { disposition: value })} />
          <InputField label="Căn cứ đối soát / lý do" required maxLength={500} value={valueOf(row.basis)} disabled={disabled} error={errors[`${key}.basis`]}
            onChange={event => update({ basis: event.target.value })} />
          {row.disposition === 'payable' && sourceKey === 'statements' && <>
            <MoneyField label="Số tiền còn phải thu (đ)" required value={chosen?.amount} disabled={disabled}
              error={errors[`${key}.amount`]} hint={`Giá trị bảng: ${money(item.totalAmount)}. Nhập phần còn lại sau đối soát.`}
              onChange={amount => setChosen({ amount })} />
            <SelectField label="Chứng từ đối soát" required placeholder="Chọn chứng từ" options={files} value={valueOf(chosen?.attachmentId)}
              disabled={disabled} error={errors[`${key}.attachmentId`] ?? (fileHint && !disabled ? fileHint : undefined)} onChange={value => setChosen({ attachmentId: value })} />
          </>}
          {row.disposition === 'supplemental' && <>
            <InputField label="Hạn quyết toán bổ sung" required type="date" min={record.effectiveOn} value={valueOf(row.deadline)} disabled={disabled}
              error={errors[`${key}.deadline`]} onChange={event => update({ deadline: event.target.value })} />
            <SelectField label="Bên phụ trách" required placeholder="Chọn bên phụ trách" options={withSaved(responsibleOptions, row.responsible)}
              value={valueOf(row.responsible)} disabled={disabled} error={errors[`${key}.responsible`]} onChange={value => update({ responsible: value })} />
          </>}
        </fieldset>;
      })}
    </ContractSection>;
  }

  function toggleUnbilled(checked: boolean) {
    const ids = unbilledIds(data);
    const saved = list(result.periodResolutions);
    const next = list(data.periods).map(period => {
      const id = valueOf(period.volumePeriodId);
      const row = saved.find(value => value.volumePeriodId === id) ?? { volumePeriodId: id };
      if (!ids.includes(id)) return row;
      return checked
        ? { ...row, disposition: 'payable', basis: valueOf(row.basis) || 'Sản lượng đã khóa, chưa lập bảng thanh toán' }
        : { ...row, disposition: '' };
    });
    onChange({ ...result, settleUnbilled: checked, periodResolutions: next });
  }

  const legal = legalItems(result);
  function setLegal(next: ExitResult[]) {
    onChange({ ...Object.fromEntries(Object.entries(result).filter(([key]) => !LEGAL_KEYS.includes(key))), items: next });
  }

  return <>
    {!basis && !disabled && <p className="contract-loading" role="status">Đang tải căn cứ xác nhận…</p>}
    {disabled && !!basis?.issues.length && <Alert tone="warning" title="Căn cứ cần kiểm tra"><ul>{basis.issues.map(issue => <li key={issue}>{issue}</li>)}</ul></Alert>}
    {!noActivityConfirmed && Array.isArray(data.warnings) && data.warnings.length > 0 && <Alert tone="info" title="Lưu ý về dữ liệu tính tiền">
      <ul>{data.warnings.map((warning, index) => <li key={index}>{String(warning)}</li>)}</ul>
      <p>Các lưu ý này không chặn xác nhận. Khoản chưa xác định được thì phân loại “Chờ quyết toán bổ sung”, không tự ghi bằng 0.</p>
    </Alert>}
    {basis && <BasisSummary stage={stage} data={data} />}

    {stage === 'legal' && <ContractSection title="Kết quả rà soát pháp lý">
      <p className="side-card__subtitle">Nếu hợp đồng và phụ lục không có điều khoản tương ứng: ghi “Chưa có điều khoản”, ghi phương án đề xuất ở “Căn cứ tính”, rồi bấm “Yêu cầu đàm phán” để Kinh doanh thống nhất với khách hàng.</p>
      <p className="side-card__subtitle">Mỗi thẻ là một điều khoản/nghĩa vụ (phí, phạt, bồi thường…). Một hồ sơ có nhiều vi phạm thì thêm nhiều thẻ.</p>
      {legal.map((item, index) => {
        const set = (key: string, value: unknown) => setLegal(legal.map((row, position) => position === index ? { ...row, [key]: value } : row));
        const err = (name: string) => errors[`items.${index}.${name}`];
        const codes = obligationCodes(item.obligation);
        return <fieldset key={index} className="contract-grid">
          <legend>Điều khoản/nghĩa vụ {index + 1}</legend>
          <InputField label="Điều khoản áp dụng" required maxLength={200} value={valueOf(item.clause)} disabled={disabled} error={err('clause')}
            hint="Ví dụ: Điều 9.2 Hợp đồng; Điều 3 Phụ lục 01." onChange={event => set('clause', event.target.value)} />
          <SelectField label="Bên vi phạm" placeholder="Chọn bên vi phạm (nếu có)" options={withSaved(partyOptions, item.violatingParty)}
            value={valueOf(item.violatingParty)} disabled={disabled}
            onChange={value => setLegal(legal.map((row, position) => position !== index ? row : { ...row, violatingParty: value, responsibleParty: valueOf(row.responsibleParty) || value }))} />
          <SelectField label="Bên chịu nghĩa vụ/chi phí" required placeholder="Chọn" options={withSaved(partyOptions, item.responsibleParty)}
            value={valueOf(item.responsibleParty)} disabled={disabled} error={err('responsibleParty')} onChange={value => set('responsibleParty', value)} />
          <MultiSelectField label="Loại nghĩa vụ" required placeholder="Chọn một hoặc nhiều loại" options={withSaved(obligationOptions(kind), Array.isArray(item.obligation) ? '' : item.obligation)}
            value={codes} disabled={disabled} error={err('obligation')}
            onChange={value => set('obligation', value.includes('none') && !codes.includes('none') ? ['none'] : value.filter(code => code !== 'none' || value.length === 1))} />
          <InputField label="Căn cứ tính (điều khoản, công thức)" required maxLength={1000} value={valueOf(item.calculationBasis)} disabled={disabled} error={err('calculationBasis')}
            hint="Ghi phương pháp và phạm vi tính theo điều khoản hoặc thỏa thuận đã xác nhận; không tự áp tỷ lệ chung." onChange={event => set('calculationBasis', event.target.value)} />
          {codes.some(code => code === 'minimum-commitment' || code === 'preparation-cost') && <MultiSelectField
            label="Hạng mục cam kết/chuẩn bị làm căn cứ" required placeholder="Chọn hạng mục Khai thác đã rà soát"
            options={reviewedPreparation.filter(row => row.category === (codes.includes('minimum-commitment') ? 'committed-volume' : 'preparation-cost')).map(row => ({ value: valueOf(row.id), label: shown(row.description) }))}
            value={Array.isArray(item.preparationItemIds) ? item.preparationItemIds.map(valueOf) : []} disabled={disabled}
            error={err('preparationItemIds')} onChange={value => set('preparationItemIds', value)} />}
          <InputField label="Hạn thanh toán theo thỏa thuận" type="date" min={record.requestedOn} value={isIsoDate(valueOf(item.paymentDeadline)) ? valueOf(item.paymentDeadline) : ''} disabled={disabled}
            hint="Ngày bên chịu nghĩa vụ phải thanh toán xong." onChange={event => set('paymentDeadline', event.target.value)} />
          {codes.includes('exemption') && <>
            <InputField label="Căn cứ miễn trừ" required maxLength={1000} value={valueOf(item.exemption)} disabled={disabled} error={err('exemption')}
              hint="Ví dụ: sự kiện bất khả kháng theo Điều 12." onChange={event => set('exemption', event.target.value)} />
            <SelectField label="Tài liệu chứng minh miễn trừ" placeholder="Chọn tài liệu (nếu có)" value={valueOf(item.exemptionAttachmentId)}
              options={files} disabled={disabled} onChange={value => set('exemptionAttachmentId', value)} />
          </>}
          {!disabled && legal.length > 1 && <Button variant="secondary" onClick={() => setLegal(legal.filter((_, position) => position !== index))}>Bỏ mục {index + 1}</Button>}
        </fieldset>;
      })}
      {!disabled && legal.length < 50 && <Button variant="secondary" onClick={() => setLegal([...legal, {}])}>+ Thêm điều khoản/nghĩa vụ</Button>}
    </ContractSection>}

    {stage === 'operations' && kind === 'termination' && <ContractSection title="Chấm dứt toàn bộ hợp đồng và quyết toán sản lượng thực tế">
      <p>Hồ sơ này chấm dứt toàn bộ hợp đồng. Ngừng một phần dịch vụ/khu vực hoặc điều chỉnh phạm vi thực hiện bằng phụ lục hợp đồng.</p>
      {basis && <ContractSection title="Tình trạng kỳ sản lượng">
        <BasisTable rows={list(data.volumePeriods)} columns={[
          { key: 'period', header: 'Kỳ sản lượng', render: row => shown(row.billingPeriod) },
          { key: 'status', header: 'Trạng thái', render: row => statusLabel(row.status) },
        ]} />
        {isIsoDate(valueOf(result.stopServiceOn)) && <p className="side-card__subtitle">Đến ngày {formatDate(valueOf(result.stopServiceOn))}: {activityAt(data, valueOf(result.stopServiceOn)) ? 'đã có sản lượng ghi nhận.' : 'chưa ghi nhận sản lượng.'}</p>}
      </ContractSection>}
      <div className="contract-grid">
        <InputField label="Ngày chấm dứt toàn bộ hợp đồng" type="date" value={record.effectiveOn} readOnly hint="Theo ngày hiệu lực hồ sơ; không phải ngày ngừng riêng một dịch vụ." />
        <div>
          {select('volumeDisposition', 'Phương án xử lý sản lượng', volumeOptions, true, 'Chọn phương án')}
          {volumeHints[valueOf(result.volumeDisposition)] && <p className="field__hint">{volumeHints[valueOf(result.volumeDisposition)]}</p>}
        </div>
        {text('settlementBasis', 'Căn cứ và phạm vi xác nhận', { required: true, maxLength: 1000, hint: 'Ví dụ: Sản lượng từ 01/11 đến 15/12 theo kỳ 2026-12 đã khóa.' })}
        {result.volumeDisposition === 'supplemental' && <>
          <InputField label="Hạn quyết toán bổ sung" required type="date" min={valueOf(result.stopServiceOn) || undefined}
            value={valueOf(result.supplementalDeadline)} disabled={disabled} error={errors.supplementalDeadline}
            hint="Không trước ngày ngừng dịch vụ." onChange={event => change('supplementalDeadline', event.target.value)} />
          {select('supplementalResponsible', 'Bên phụ trách quyết toán bổ sung', responsibleOptions)}
        </>}
      </div>
    </ContractSection>}

    {stage === 'operations' && <ContractSection title="Cam kết chưa thực hiện và nguồn lực đã chuẩn bị">
      <p>Rà soát lịch giao/nhận, sản lượng tối thiểu, nhân công, phương tiện, vật tư hoặc nhà thầu đã chuẩn bị. Đây là căn cứ đánh giá, không phải sản lượng thực tế và không tự cộng vào khoản phải thu.</p>
      {preparation.map((row, index) => {
        const set = (patch: ExitResult) => change('preparationItems', preparation.map((item, position) => position === index ? { ...item, ...patch } : item));
        const err = (field: string) => errors[`preparationItems.${index}.${field}`];
        return <fieldset key={valueOf(row.id)} className="contract-grid"><legend>Hạng mục {index + 1}</legend>
          <SelectField label="Nhóm" required placeholder="Chọn nhóm" value={valueOf(row.category)} disabled={disabled} error={err('category')}
            options={[{ value: 'committed-volume', label: 'Cam kết chưa thực hiện' }, { value: 'preparation-cost', label: 'Nguồn lực/chi phí chuẩn bị' }]} onChange={category => set({ category })} />
          <InputField label="Nội dung và phạm vi cam kết/chuẩn bị" required value={valueOf(row.description)} disabled={disabled} error={err('description')} onChange={event => set({ description: event.target.value })} />
          <InputField label="Ngày dự kiến thực hiện" required type="date" value={valueOf(row.scheduledOn)} disabled={disabled} error={err('scheduledOn')} onChange={event => set({ scheduledOn: event.target.value })} />
          <InputField label="Sản lượng cam kết" required={row.category === 'committed-volume'} error={err('quantity')} type="number" min={0} step="any" value={valueOf(row.quantity)} disabled={disabled} onChange={event => set({ quantity: event.target.value === '' ? null : Number(event.target.value) })} />
          <InputField label="Đơn vị cam kết" required={row.category === 'committed-volume'} error={err('unit')} value={valueOf(row.unit)} disabled={disabled} onChange={event => set({ unit: event.target.value })} />
          <MoneyField label="Giá trị tham chiếu trước thu hồi (đ)" required={row.recoverableAmount != null} hint="Không bắt buộc biết giá trị lúc rà soát. Để trống cả hai ô nếu chưa xác định; không nhập 0 thay cho chưa biết." value={row.grossAmount} disabled={disabled} error={err('grossAmount')} onChange={grossAmount => set({ grossAmount })} />
          <MoneyField label="Phần thu hồi/tái sử dụng được (đ)" required={row.grossAmount != null} hint="Nhập cùng giá trị trước thu hồi, hoặc để trống cả hai nếu chưa xác định." value={row.recoverableAmount} disabled={disabled} error={err('recoverableAmount')} onChange={recoverableAmount => set({ recoverableAmount })} />
          <p>Giá trị còn lại tham chiếu: {isAmount(row.grossAmount) && isAmount(row.recoverableAmount) && row.recoverableAmount <= row.grossAmount ? formatMoney(row.grossAmount - row.recoverableAmount) : 'Chưa xác định'}. Pháp lý xác định trách nhiệm, Kế toán đối soát; chưa phải số tiền bồi thường.</p>
          <SelectField label="Tài liệu làm căn cứ (nếu có)" placeholder="Chọn tài liệu" options={files} value={valueOf(row.attachmentId)} disabled={disabled} onChange={attachmentId => set({ attachmentId })} />
          {!disabled && <Button variant="secondary" onClick={() => change('preparationItems', preparation.filter((_, position) => position !== index))}>Bỏ hạng mục</Button>}
        </fieldset>;
      })}
      {!disabled && preparation.length < 100 && <Button variant="secondary" onClick={() => change('preparationItems', [...preparation, { id: crypto.randomUUID() }])}>Thêm cam kết/chi phí chuẩn bị</Button>}
      {flag('preparationReviewed', 'Đã rà soát đầy đủ cam kết và nguồn lực chuẩn bị; nếu không có, giữ danh sách trống', preparationReviewed => onChange({ ...result, preparationReviewed, preparationItems: preparation }))}
      {errors.preparationReviewed && <p className="field__error">{errors.preparationReviewed}</p>}
    </ContractSection>}

    {stage === 'operations' && kind === 'cancellation' && <ContractSection title="Chi phí chuẩn bị vận hành đã phát sinh">
      <p className="side-card__subtitle">Ghi các chi phí phát sinh từ ngày ký đến ngày hủy (điều động phương tiện, thiết bị, nhân sự…), mỗi khoản kèm chứng từ.</p>
      {flag('noCosts', 'Không phát sinh chi phí vận hành')}
      {result.noCosts === true && rows.length > 0 && <p className="side-card__subtitle">Các khoản đã nhập được giữ lại nếu bỏ chọn, nhưng không được tính.</p>}
    </ContractSection>}

    {stage === 'accounting' && kind === 'termination' && <>
      {resolutions('periods')}
      {typeof data.unbilledTotal === 'number' && unbilledIds(data).length > 0 && <ContractSection title="Tiền sản lượng chưa lập bảng thanh toán">
        {flag('settleUnbilled', `Tính ${formatMoney(data.unbilledTotal)} tiền sản lượng chưa lập bảng vào số tiền chấm dứt`, toggleUnbilled)}
        <p className="side-card__subtitle">Khi bật, các kỳ có sản lượng chưa lập bảng được tự động phân loại “Tính tự động vào số tiền chấm dứt”. Khi tắt, cần phân loại lại từng kỳ.</p>
      </ContractSection>}
      {!noActivityConfirmed && basis && typeof data.unbilledTotal !== 'number' && list(data.periods).length > 0 &&
        <p className="side-card__subtitle">Chưa tính được tiền sản lượng chưa lập bảng (thiếu bản khóa hoặc đơn giá). Phân loại các kỳ còn thiếu là “Chờ quyết toán bổ sung”.</p>}
      {resolutions('statements')}
      {basis && list(data.statements).length === 0 && <p className="side-card__subtitle">Hợp đồng chưa có bảng thanh toán — không cần chọn.</p>}
      <ContractSection title="Công nợ khác">
        <div className="contract-grid">
          <MoneyField label="Công nợ khác ngoài các bảng/kỳ ở trên (đ)" required value={result.outstandingDebt} disabled={disabled} error={errors.outstandingDebt}
            hint="Ghi 0 nếu đã đối soát và không còn khoản nào khác." onChange={amount => change('outstandingDebt', amount)} />
          {debt !== null && debt > 0 && <>
            {select('debtSide', 'Chiều công nợ', sideOptions)}
            {text('additionalDebtBasis', 'Căn cứ công nợ khác', { required: true, maxLength: 1000 })}
            <SelectField label="Chứng từ đối chiếu công nợ" required placeholder="Chọn tài liệu đính kèm" value={valueOf(result.debtAttachmentId)} options={files}
              disabled={disabled} error={errors.debtAttachmentId} onChange={value => change('debtAttachmentId', value)} />
            {onUploadDebtProof && !disabled && <InputField label="Hoặc tải chứng từ mới" type="file" accept=".pdf,.doc,.docx,.xls,.xlsx,.jpg,.jpeg,.png" onChange={event => {
              const file = event.target.files?.[0];
              event.target.value = '';
              if (file) void onUploadDebtProof(file);
            }} />}
          </>}
        </div>
      </ContractSection>
    </>}

    {stage === 'accounting' && <ContractSection title="Phí, phạt, bồi thường và khoản khác">
      {kind === 'cancellation' && operationsCost.length > 0 && <p>Chi phí Khai thác đã tập hợp: <strong>{formatMoney(costTotal(operationsCost[0]))}</strong> — căn cứ cho khoản “Phí hủy ngang”.</p>}
      <p className="side-card__subtitle">Đối chiếu với kết quả Pháp chế ở trên. Phải thu = khách hàng trả cho doanh nghiệp; phải trả = doanh nghiệp trả/hoàn cho khách hàng.</p>
      {legalCharges.length > 0 && <p className="side-card__subtitle">Các khoản theo kết quả Pháp chế được điền sẵn loại, chiều, căn cứ và hạn; Kế toán nhập số tiền. Khoản ngoài điều khoản (hoàn cọc, khoản khác) thì thêm tay.</p>}
      {!disabled && result.noCharges !== true && missingLegal.length > 0 && <Button variant="secondary" onClick={() => change('charges', [...rows, ...missingLegal])}>
        Lấy {missingLegal.length} khoản từ kết quả Pháp chế</Button>}
      {flag('noCharges', 'Không phát sinh phí, phạt hoặc nghĩa vụ khác')}
      {result.noCharges === true && text('noChargesBasis', 'Căn cứ không phát sinh', { required: true, maxLength: 1000, hint: 'Ví dụ: Theo kết quả Pháp chế, hợp đồng không quy định phí chấm dứt và không có vi phạm.' })}
    </ContractSection>}

    {((stage === 'accounting' && result.noCharges !== true) || (stage === 'operations' && kind === 'cancellation' && result.noCosts !== true)) && <>
      {rows.map((row, index) => <fieldset key={index} className="contract-grid">
        <legend>Khoản {index + 1}</legend>
        {stage === 'operations' ? <>
          <InputField label="Nội dung chi phí" required maxLength={500} value={valueOf(row.description)} disabled={disabled} error={errors[`costs.${index}.description`]}
            onChange={event => setRow(index, { description: event.target.value })} />
          <InputField label="Ngày phát sinh" required type="date" min={record.signedOn ?? undefined} max={todayIso() < record.effectiveOn ? todayIso() : record.effectiveOn} value={valueOf(row.date)} disabled={disabled} error={errors[`costs.${index}.date`]}
            onChange={event => setRow(index, { date: event.target.value })} />
          <SelectField label="Chứng từ" required placeholder="Chọn chứng từ đính kèm" value={valueOf(row.attachmentId)} options={files} disabled={disabled}
            error={errors[`costs.${index}.attachmentId`] ?? (fileHint && !disabled ? fileHint : undefined)} onChange={value => setRow(index, { attachmentId: value })} />
        </> : <>
          <SelectField label="Loại nghĩa vụ" required placeholder="Chọn loại nghĩa vụ" value={valueOf(row.kind)} options={withSaved(kinds, row.kind)} disabled={disabled}
            error={errors[`charges.${index}.kind`]} onChange={value => setRow(index, payableOnly(value) ? { kind: value, side: 'payable' } : { kind: value })} />
          {['minimum-commitment', 'preparation-cost'].includes(valueOf(row.kind)) && <SelectField label="Mục Pháp lý đã xác nhận" required placeholder="Chọn căn cứ Pháp lý"
            options={approvedLegal.map((item, position) => ({ item, position })).filter(({ item }) => obligationCodes(item.obligation).includes(valueOf(row.kind))).map(({ item, position }) => ({ value: String(position), label: `${position + 1}. ${shown(item.clause)} — ${shown(item.calculationBasis)}` }))}
            value={valueOf(row.legalItemIndex)} disabled={disabled} error={errors[`charges.${index}.legalItemIndex`]}
            onChange={value => setRow(index, { legalItemIndex: value === '' ? null : Number(value) })} />}
          <SelectField label="Phải thu hay phải trả" required placeholder="Chọn chiều" value={valueOf(row.side)} options={sideOptions}
            disabled={disabled || payableOnly(row.kind)} error={errors[`charges.${index}.side`]} onChange={value => setRow(index, { side: value })} />
          <InputField label="Căn cứ tính" required maxLength={500} value={valueOf(row.basis)} disabled={disabled} error={errors[`charges.${index}.basis`]}
            hint="Đối chiếu điều khoản/thỏa thuận và phương pháp tính do Pháp lý xác nhận." onChange={event => setRow(index, { basis: event.target.value })} />
          <InputField label="Hạn thanh toán" required={Number(row.amount) > 0} type="date" min={record.requestedOn} value={valueOf(row.dueOn)} disabled={disabled}
            error={errors[`charges.${index}.dueOn`]} onChange={event => setRow(index, { dueOn: event.target.value })} />
        </>}
        <MoneyField label="Số tiền (đ)" required value={row.amount} disabled={disabled} error={errors[`${rowsKey}.${index}.amount`]}
          onChange={amount => setRow(index, { amount })} />
        {!disabled && <Button variant="secondary" onClick={() => change(rowsKey, rows.filter((_, position) => position !== index))}>Bỏ khoản {index + 1}</Button>}
      </fieldset>)}
      {!disabled && <Button variant="secondary" onClick={() => change(rowsKey, [...rows, stage === 'operations' ? { date: todayIso() < record.effectiveOn ? todayIso() : record.effectiveOn } : {}])}>
        {stage === 'operations' ? 'Thêm khoản chi phí' : 'Thêm khoản phí/phạt'}</Button>}
    </>}

    {stage === 'accounting' && <ContractSection title="Tổng nghĩa vụ đã xác định">
      {hasSupplemental && <p className="side-card__subtitle">Còn khoản chờ quyết toán bổ sung; tổng dưới đây chỉ gồm các khoản đã xác định.</p>}
      <dl className="contract-summary">
        <Summary label="Tổng phải thu" value={disabled && typeof result.totalReceivable === 'number' ? money(result.totalReceivable) : canPreviewTotals ? formatMoney(previewReceivable) : 'Chưa đủ dữ liệu'} />
        <Summary label="Tổng phải trả" value={disabled && typeof result.totalPayable === 'number' ? money(result.totalPayable) : canPreviewTotals ? formatMoney(previewPayable) : 'Chưa đủ dữ liệu'} />
      </dl>
    </ContractSection>}
    {stage === 'operations' && data.through ? <p className="side-card__subtitle">Tổng hợp đến {formatDate(shown(data.through))}.</p> : null}
  </>;
}
