export type PaymentStatus =
  | 'Draft' | 'Calculated' | 'Reconciled' | 'Submitted' | 'Approved' | 'Signing' | 'Signed' | 'Issued' | 'Rejected' | 'Revision' | 'Cancelled';

export type PaymentContractOption = {
  contractId: string;
  contractCode: string;
  contractStatus: string;
  customerId: string;
  customerName: string;
  customerSuspended: boolean;
  periods: string[];
};

export type PaymentIssue = { code: string; message: string; items?: string[] | null };

export type PaymentPreviewLine = {
  volumeLineId: string;
  serviceName: string;
  areaCode: string | null;
  unit: string;
  quantity: number;
  unitPrice: number | null;
};

export type PaymentCheckResult = {
  canCreate: boolean;
  issues: PaymentIssue[];
  warnings: PaymentIssue[];
  preview: {
    volumeRevision: number;
    lockedBy: string | null;
    lockedAt: string | null;
    priceList: string | null;
    lines: PaymentPreviewLine[];
    sourceToken: string;
  } | null;
  existing: { code: string; status: PaymentStatus } | null;
};

export type PaymentLine = {
  lineId: string;
  volumeLineId: string;
  serviceName: string;
  areaCode: string | null;
  unit: string;
  quantity: number;
  unitPrice: number;
  amount: number;
  changed: boolean;
};

export type PaymentCheckItem = { code: string; message: string; passed: boolean };

export type PaymentDetail = {
  id: string;
  code: string;
  status: PaymentStatus;
  contractCode: string;
  customerName: string;
  billingPeriod: string;
  createdBy: string;
  createdAt: string;
  source: {
    volumeRevision: number;
    lockedBy: string | null;
    lockedAt: string | null;
    priceList: string;
    priceListFrom: string;
    customerName: string;
    taxCode: string;
  };
  lines: PaymentLine[];
  subtotal: number;
  taxAmount: number;
  totalAmount: number;
  checks: PaymentCheckItem[];
  sourceChange: { message: string; newVolumeRevision: number | null; periodUnlocked: boolean } | null;
  warnings: PaymentIssue[];
};

export type PaymentTab = 'all' | 'processing' | 'approval' | 'issued';

export type PaymentListRow = {
  id: string;
  code: string;
  customerName: string;
  contractCode: string;
  billingPeriod: string;
  totalAmount: number;
  volumeRevision: number;
  latestVolumeRevision: number | null;
  status: PaymentStatus;
  updatedAt: string;
};

export type PaymentPage = {
  items: PaymentListRow[];
  total: number;
  page: number;
  pageSize: number;
  counts: { all: number; processing: number; approval: number; issued: number };
};
