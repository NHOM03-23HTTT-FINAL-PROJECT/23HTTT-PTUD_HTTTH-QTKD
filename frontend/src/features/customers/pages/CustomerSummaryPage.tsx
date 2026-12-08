import { useEffect, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { Button } from '@/components/button/Button';
import { Alert } from '@/components/feedback/Alert';
import { StatusBadge } from '@/components/status-badge/StatusBadge';
import { apiRequest } from '@/lib/http/client';
import type { Customer } from '../types/customer';
import { CUSTOMER_STATUS_BADGE } from './CustomerDetailPage';
import '@/features/areas/styles/areas-detail.css';
import './CustomerPages.css';

export function CustomerSummaryPage() {
  const { code = '' } = useParams();
  const navigate = useNavigate();
  const [state, setState] = useState<{ code: string; customer?: Customer; failed?: boolean }>({ code: '' });

  useEffect(() => {
    let current = true;
    apiRequest<Customer>(`/customers/${encodeURIComponent(code)}/summary`)
      .then((customer) => { if (current) setState({ code, customer }); })
      .catch(() => { if (current) setState({ code, failed: true }); });
    return () => { current = false; };
  }, [code]);

  if (state.code !== code) return <Alert tone="info" title="Đang tải hồ sơ khách hàng" />;
  const { customer } = state;
  if (!customer) return <Alert tone="danger" title="Không thể mở hồ sơ này">Hồ sơ không tồn tại hoặc bạn không có quyền truy cập.</Alert>;

  const badge = CUSTOMER_STATUS_BADGE[customer.status];
  const sections = [
    ['Thông tin định danh', [
      ['Tên khách hàng', customer.name],
      ['Mã số thuế', customer.taxCode],
      ['Địa chỉ', customer.address],
      ['Người đại diện', customer.representative],
    ]],
    ['Đầu mối liên hệ', [
      ['Người liên hệ', customer.contactName],
      ['Chức vụ', customer.contactTitle],
      ['Số điện thoại', customer.phone],
      ['Email', customer.email],
    ]],
  ] as const;

  return (
    <>
      <div className="page-header">
        <div className="page-header__title">
          <div className="customer-title">
            <h1>{customer.name}</h1>
            <StatusBadge label={badge.label} tone={badge.tone} />
          </div>
          <p>{customer.code} · MST {customer.taxCode} · Nhân viên phụ trách {customer.ownerName} · Chế độ chỉ xem</p>
        </div>
        <div className="page-header__actions">
          <Button variant="secondary" onClick={() => navigate(-1)}>Quay lại</Button>
        </div>
      </div>
      <div className="customer-layout">
        <div className="customer-layout__main">
          {sections.map(([title, rows]) => (
            <section key={title} className="customer-card">
              <div className="customer-card__heading">
                <h2>{title}</h2>
              </div>
              <dl className="area-detail__grid">
                {rows.map(([label, value]) => (
                  <div key={label} className="area-detail__item">
                    <dt>{label}</dt>
                    <dd>{value || 'Chưa có'}</dd>
                  </div>
                ))}
              </dl>
            </section>
          ))}
        </div>
      </div>
    </>
  );
}
