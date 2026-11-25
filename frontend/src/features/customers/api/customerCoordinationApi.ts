import { apiRequest } from '@/lib/http/client';

/** Yêu cầu một phòng ban xử lý phần việc của mình sau khi khách hàng bị tạm ngưng, và phản hồi của phòng đó. */
export type CustomerCoordination = {
  id: string;
  customerId: string;
  customerCode: string;
  customerName: string;
  decisionId: string;
  department: string;
  content: string;
  requestedBy: string;
  requestedAt: string;
  reply?: string | null;
  repliedBy?: string | null;
  repliedAt?: string | null;
};

export const COORDINATION_DEPARTMENTS: Record<string, string> = { KD: 'Kinh doanh', KT: 'Khai thác', KTOAN: 'Kế toán', PC: 'Pháp chế' };

export const customerCoordinationApi = {
  inbox: () => apiRequest<CustomerCoordination[]>('/customer-coordination/inbox'),
  reply: (id: string, reply: string) =>
    apiRequest<CustomerCoordination>(`/customer-coordination/${encodeURIComponent(id)}/reply`, { method: 'POST', body: JSON.stringify({ reply }) }),
  forCustomer: (code: string) => apiRequest<CustomerCoordination[]>(`/customers/${encodeURIComponent(code)}/coordination`),
};
