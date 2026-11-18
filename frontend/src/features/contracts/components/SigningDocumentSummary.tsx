import { useState } from 'react';
import { Alert } from '@/components/feedback/Alert';
import { Icon } from '@/components/icon/Icon';
import { formatDate, formatMoney } from '@/utils/format';
import { downloadDocumentFile } from '../api/documentApi';
import type { SigningFormOptions } from '../types/signing';
import { documentBadge, documentErrorMessage } from '../utils/documentPresentation';
import { readSigningSnapshot } from '../utils/signingSnapshot';
import { formatFileSize } from './ContractFileUpload';
import { ContractSection, Summary } from './ContractFormParts';
import '../pages/Signing.css';

const shown = (value: string | undefined) => value?.trim() || '—';
const date = (value: string) => value ? formatDate(value) : '—';

/** Approved snapshot only; missing identity and approval metadata are never inferred. */
export function SigningDocumentSummary({ options, kind }: { options: SigningFormOptions; kind: 'contract' | 'appendix' }) {
  const preview = readSigningSnapshot(options.snapshot);
  const appendix = kind === 'appendix';
  const company = options.companyIdentity;
  const customer = preview.customer;
  const [fileError, setFileError] = useState('');
  const [downloading, setDownloading] = useState<string | null>(null);
  return <>
    <ContractSection title={appendix ? '1. Thông tin phụ lục' : '1. Thông tin hồ sơ'} description="Chỉ đọc – lấy từ hồ sơ đã phê duyệt.">
      <dl className="contract-summary signing-summary">
        <Summary label={appendix ? 'Mã phụ lục' : 'Mã hợp đồng'} value={options.code} />
        <Summary label="Loại hồ sơ" value={appendix ? 'Phụ lục' : 'Hợp đồng'} />
        <Summary label={appendix ? 'Tên phụ lục' : 'Tên hợp đồng'} value={shown(options.title)} />
        <Summary label="Trạng thái · Phiên bản" value={`${documentBadge(options.status).label} · v${options.version}`} />
        {appendix && <><Summary label="Hợp đồng gốc" value={shown(preview.parentCode)} /><Summary label="Thời gian áp dụng" value={`${date(preview.effectiveFrom)} – ${date(preview.effectiveTo)}`} /></>}
      </dl>
    </ContractSection>
    <hr className="contract-divider" />
    <ContractSection title="2. Doanh nghiệp và khách hàng" description="Chỉ đọc – lấy từ hồ sơ đã phê duyệt.">
      <dl className="contract-summary signing-summary">
        <Summary label="Doanh nghiệp" value={`${shown(company.name)} · MST ${shown(company.taxCode)}`} />
        <Summary label="Khách hàng" value={`${shown(customer.name)} · MST ${shown(customer.taxCode)}`} />
        <Summary label="Địa chỉ doanh nghiệp" value={shown(company.address)} />
        <Summary label="Địa chỉ khách hàng" value={shown(customer.address)} />
        <Summary label="Email doanh nghiệp" value={shown(company.email)} />
        <Summary label="Liên hệ khách hàng" value={shown([customer.contactName || customer.representative, customer.phone, customer.email].filter(Boolean).join(' · '))} />
      </dl>
    </ContractSection>
    <hr className="contract-divider" />
    <ContractSection title={appendix ? '3. Nội dung điều chỉnh' : '3. Dịch vụ, giá trị và thời gian hiệu lực'} description="Chỉ đọc – lấy từ hồ sơ đã phê duyệt.">
      <dl className="contract-summary signing-summary">
        {!appendix && <><Summary label="Dịch vụ & khu vực" value={shown(preview.services.map(item => [item.serviceName || item.serviceCode, item.areaName || item.areaCode].filter(Boolean).join(' · ')).join('\n'))} /><Summary label="Giá trị hợp đồng" value={preview.value === null ? '—' : formatMoney(preview.value)} /><Summary label="Thời gian hiệu lực" value={`${date(preview.effectiveFrom)} – ${date(preview.effectiveTo)}`} /><Summary label="Điều khoản thanh toán" value={shown(preview.paymentTerms)} /></>}
        {appendix && preview.appendix && <>
          {preview.appendix.originalEndDate && <><Summary label="Kết thúc trước điều chỉnh" value={date(preview.appendix.originalEndDate)} /><Summary label="Kết thúc sau điều chỉnh" value={date(preview.appendix.newContractEndDate)} /></>}
          {(preview.appendix.termsBefore || preview.appendix.termsAfter) && <><Summary label="Điều khoản trước điều chỉnh" value={shown(preview.appendix.termsBefore)} /><Summary label="Điều khoản sau điều chỉnh" value={shown(preview.appendix.termsAfter)} /></>}
          {(preview.appendix.otherBefore || preview.appendix.otherAfter || preview.appendix.otherName) && <><Summary label={`${preview.appendix.otherName || 'Nội dung'} trước điều chỉnh`} value={shown(preview.appendix.otherBefore)} /><Summary label="Sau điều chỉnh" value={shown(preview.appendix.otherAfter)} /></>}
          {preview.services.length > 0 && <Summary label="Dịch vụ & khu vực điều chỉnh" value={preview.services.map(item => [item.operation === 'add' ? 'Thêm' : item.operation === 'remove' ? 'Bỏ' : '', item.serviceName || item.serviceCode, item.areaName || item.areaCode].filter(Boolean).join(' · ')).join('\n')} />}
          <Summary label="Lý do điều chỉnh" value={shown(preview.appendix.reason)} />
        </>}
        {appendix && !preview.appendix && <Summary label="Nội dung điều chỉnh" value="—" />}
      </dl>
    </ContractSection>
    <hr className="contract-divider" />
    <ContractSection title="4. Tài liệu đã được phê duyệt" description="Chỉ đọc – tài liệu đã được phê duyệt, không thay đổi khi gửi ký.">
      {preview.attachments.length === 0 ? <p className="side-card__subtitle">Chưa có tệp đính kèm.</p> : <ul className="signing-files">
        {preview.attachments.map((file, index) => <li key={file.id || `${file.name}-${index}`}><Icon name="file" size={20} /><div>{file.id ? <button type="button" className="contract-link" disabled={downloading !== null} onClick={() => { setFileError(''); setDownloading(file.id); void downloadDocumentFile(kind, options.code, file.id, file.name).catch(error => setFileError(documentErrorMessage(error))).finally(() => setDownloading(null)); }}>{downloading === file.id ? 'Đang tải…' : shown(file.name)}</button> : <span>{shown(file.name)}</span>}<small>{formatFileSize(file.size)}</small></div></li>)}
      </ul>}
      {fileError && <Alert tone="danger" title="Không thể tải tài liệu">{fileError}</Alert>}
    </ContractSection>
  </>;
}
