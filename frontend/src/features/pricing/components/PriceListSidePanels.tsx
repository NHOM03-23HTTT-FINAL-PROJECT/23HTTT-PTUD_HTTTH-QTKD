import { StatusBadge } from '@/components/status-badge/StatusBadge';

const RULES = [
  'Khách hàng không bị tạm ngưng; hợp đồng ở trạng thái Đã ký.',
  'Phạm vi áp dụng phải rõ: khách hàng, hợp đồng và nhóm hoặc loại dịch vụ.',
  'Dịch vụ phải thuộc hợp đồng; mỗi loại dịch vụ chỉ có một đơn giá.',
  'Dịch vụ gắn mặt bằng chọn khu vực đang Hoạt động, thuộc khu vực thực hiện của hợp đồng.',
  'Thời gian hiệu lực nằm trong thời hạn hợp đồng; ngày bắt đầu không sau ngày kết thúc.',
  'Không trùng thời gian với bảng giá Đã duyệt/Đang áp dụng cùng đối tượng.',
  'Lưu dự thảo chưa gửi khách hàng; có thể chỉnh sửa trước khi gửi xác nhận.',
];

/** Cột phải của frame 01.x: thông tin hệ thống ghi nhận và quy tắc nhập liệu. */
export function PriceListSidePanels({ owner }: { owner: string }) {
  return (
    <aside className="price-side">
      <section className="price-card">
        <h2>Thông tin quản lý</h2>
        <p className="price-card__hint">Do hệ thống ghi nhận khi lưu, không nhập hoặc sửa tại biểu mẫu.</p>
        <dl className="price-meta">
          <dt>Mã bảng giá</dt>
          <dd>Hệ thống cấp khi lưu</dd>
          <dt>Trạng thái</dt>
          <dd><StatusBadge label="Dự thảo" tone="neutral" /></dd>
          <dt>Người lập</dt>
          <dd>{owner}</dd>
          <dt>Thời điểm lập</dt>
          <dd>Ghi nhận khi lưu dự thảo</dd>
        </dl>
      </section>
      <section className="price-card">
        <h2>Quy tắc nhập liệu</h2>
        <ul className="price-rules">
          {RULES.map((rule) => <li key={rule}>{rule}</li>)}
        </ul>
      </section>
    </aside>
  );
}
