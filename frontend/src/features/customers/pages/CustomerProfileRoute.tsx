import { useAuth } from '@/app/providers/AuthProvider';
import { BusinessRoute } from '@/app/router/BusinessRoute';
import { readsCustomerSummary } from '../utils/contractReaders';
import { CustomerDetailPage } from './CustomerDetailPage';
import { CustomerSummaryPage } from './CustomerSummaryPage';

export function CustomerProfileRoute() {
  const { can, user } = useAuth();
  const summary = !can('customers.view') && readsCustomerSummary(user?.roles);
  return (
    <BusinessRoute permission={summary ? 'contracts.view' : 'customers.view'} label="Hồ sơ khách hàng" apiReady>
      {summary ? <CustomerSummaryPage /> : <CustomerDetailPage />}
    </BusinessRoute>
  );
}
