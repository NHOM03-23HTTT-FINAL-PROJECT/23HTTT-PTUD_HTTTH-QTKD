import { Link } from 'react-router-dom';
import { ROUTES } from '@/constants/routes';
import { formatDate, formatMoney } from '@/utils/format';
import type { ReviewPriceList } from '../api/approvalApi';
import '@/features/pricing/pages/PriceList.css';
import { ContractSection } from './ContractFormParts';

/** Price lists submitted with the contract, as pinned in the approval round. */
export function ReviewPriceLists({ lists }: { lists: ReviewPriceList[] }) {
  return (
    <ContractSection title="Bảng giá trình kèm" summary={`${lists.length} bảng giá · khách hàng đã đồng ý`}>
      {lists.map(list => (
        <div key={list.code} className="review-price-list">
          <p>
            <Link to={ROUTES.priceListDetail(list.code)}><strong>{list.code}</strong></Link>
            {` · Phiên bản ${list.version} · ${formatDate(list.effectiveFrom)} – ${formatDate(list.effectiveTo)}`}
          </p>
          <table className="price-table">
            <thead><tr><th>Dịch vụ</th>{list.lines.some(l => l.area) && <th>Khu vực</th>}<th>Đơn vị</th><th>Đơn giá</th><th>Thuế</th></tr></thead>
            <tbody>
              {list.lines.map((line, index) => (
                <tr key={index}>
                  <td>{line.service}</td>{list.lines.some(l => l.area) && <td>{line.area ?? '—'}</td>}<td>{line.unit}</td>
                  <td>{formatMoney(line.unitPrice)}</td><td>{line.taxRate}%</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ))}
    </ContractSection>
  );
}
