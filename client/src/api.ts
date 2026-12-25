// Alla anrop till API:et, och formen på svaren. Belopp är tal i JSON och visas bara, räknas aldrig om här.

export type Role = 'Registrar' | 'Approver' | 'Admin';
export type Status = 'Pending' | 'Approved' | 'Rejected';

export interface Me {
  id: string;
  name: string;
  role: Role;
  company: string;
  isDemo: boolean;
}

export interface InvoiceSummary {
  id: string;
  number: string;
  supplier: string;
  issueDate: string;
  dueDate: string | null;
  payable: number;
  currency: string;
  status: Status;
  registeredAt: string;
  errors: number;
  warnings: number;
}

export interface Finding {
  code: string;
  severity: 'Error' | 'Warning';
  message: string;
  /** Raden på fakturan, räknat från 0. Tomt om det gäller hela fakturan. */
  line: number | null;
}

export interface InvoiceDetail {
  id: string;
  status: Status;
  invoice: {
    number: string;
    issueDate: string;
    dueDate: string | null;
    currency: string;
    supplier: { name: string; organisationNumber: string | null };
    buyer: { name: string; organisationNumber: string | null };
    orderNumber: string | null;
    lines: { itemNumber: string | null; description: string; quantity: number; unitPrice: number; amount: number; baseQuantity: number; adjustment: number }[];
    vatSubtotals: { taxableAmount: number; vatAmount: number; rate: number }[];
    allowances: number;
    charges: number;
    totals: { lines: number; withoutVat: number; vat: number; withVat: number; payable: number; prepaid: number; rounding: number };
  };
  findings: Finding[];
  history: { type: 'Registered' | 'Approved' | 'Rejected'; user: string; comment: string | null; at: string }[];
  canDecide: boolean;
  canBeApproved: boolean;
}

export interface OrderLine {
  itemNumber: string;
  description: string;
  quantity: number;
  unitPrice: number;
}

export interface NewOrder {
  number: string;
  supplierName: string;
  supplierOrganisationNumber: string;
  currency: string;
  lines: OrderLine[];
}

export type Order = NewOrder & { id: string };

export interface User {
  id: string;
  name: string;
  role: Role;
  email: string | null;
}

export interface NewUser {
  email: string;
  name: string;
  password: string;
  role: Role;
}

export class ApiError extends Error {
  constructor(message: string, readonly status: number) {
    super(message);
  }
}

async function request<T>(method: string, path: string, body?: BodyInit, contentType = 'application/json'): Promise<T> {
  let response: Response;
  try {
    response = await fetch(`/api${path}`, { method, body, headers: body === undefined ? undefined : { 'Content-Type': contentType } });
  } catch {
    throw new ApiError('Det gick inte att nå servern. Kontrollera anslutningen och försök igen.', 0);
  }
  if (!response.ok) throw new ApiError(await errorMessage(response), response.status);
  return (response.headers.get('Content-Type')?.includes('json') ? await response.json() : undefined) as T;
}

/** Servern förklarar felet på svenska i detail, eller per fält i errors. */
async function errorMessage(response: Response): Promise<string> {
  const problem = (await response.json().catch(() => null)) as { detail?: string; errors?: Record<string, string[]> } | null;
  if (problem?.errors) return Object.values(problem.errors).flat().join(' ');
  if (problem?.detail) return problem.detail;
  if (response.status === 429) return 'För många försök. Vänta en minut och prova igen.';
  return 'Något gick fel hos oss. Försök igen om en stund.';
}

const post = <T = void>(path: string, body?: unknown) =>
  request<T>('POST', path, body === undefined ? undefined : JSON.stringify(body));

export const api = {
  /** Den inloggade, eller null om ingen är inloggad. */
  me: () =>
    request<Me>('GET', '/auth/me').catch((e: unknown) => {
      if (e instanceof ApiError && e.status === 401) return null;
      throw e;
    }),
  login: (email: string, password: string) => post('/auth/login', { email, password }),
  logout: () => post('/auth/logout'),
  startDemo: () => post('/demo'),
  switchRole: (role: Role) => post(`/demo/role/${role}`),
  invoices: () => request<InvoiceSummary[]>('GET', '/invoices'),
  invoice: (id: string) => request<InvoiceDetail>('GET', `/invoices/${id}`),
  upload: (file: Blob | string) => request<{ id: string }>('POST', '/invoices', file, 'application/xml'),
  approve: (id: string) => post(`/invoices/${id}/approve`),
  reject: (id: string, comment: string) => post(`/invoices/${id}/reject`, { comment }),
  orders: () => request<Order[]>('GET', '/orders'),
  createOrder: (order: NewOrder) => post<{ id: string }>('/orders', order),
  users: () => request<User[]>('GET', '/users'),
  createUser: (user: NewUser) => post<User>('/users', user),
};
