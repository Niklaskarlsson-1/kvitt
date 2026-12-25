import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { vi } from 'vitest';
import type { InvoiceDetail, Me } from '../api.ts';
import { App } from '../App.tsx';

export type Reply = { status?: number; body?: unknown };
export type Call = { method: string; path: string; body?: unknown };

/** Svarar på anrop i stället för API:et. Nycklarna ser ut som "GET /invoices". */
export function fakeServer(replies: Record<string, Reply | ((call: Call) => Reply)>) {
  const calls: Call[] = [];
  vi.stubGlobal('fetch', async (url: string, init: RequestInit = {}) => {
    const call = { method: init.method ?? 'GET', path: url.replace('/api', ''), body: init.body };
    calls.push(call);
    const reply = replies[`${call.method} ${call.path}`];
    if (!reply) throw new Error(`Oväntat anrop: ${call.method} ${call.path}`);
    const { status = 200, body } = typeof reply === 'function' ? reply(call) : reply;
    return new Response(body === undefined ? null : JSON.stringify(body), {
      status: body === undefined && status === 200 ? 204 : status,
      headers: body === undefined ? {} : { 'Content-Type': 'application/json' },
    });
  });
  return calls;
}

export function open(path = '/') {
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter initialEntries={[path]}>
        <App />
      </MemoryRouter>
    </QueryClientProvider>,
  );
}

export const me = (changes: Partial<Me> = {}): Me => ({ id: 'u1', name: 'Charlie Chef', role: 'Approver', company: 'Exempel AB', isDemo: true, ...changes });

export const detail = (changes: Partial<InvoiceDetail> = {}): InvoiceDetail => ({
  id: 'i1',
  status: 'Pending',
  invoice: {
    number: '2027-102',
    issueDate: '2027-01-15',
    dueDate: '2027-02-14',
    currency: 'SEK',
    supplier: { name: 'Påhittade Dörrar AB', organisationNumber: '5599990001' },
    buyer: { name: 'Exempelbygg AB', organisationNumber: null },
    orderNumber: 'B-1042',
    lines: [
      { itemNumber: 'D-100', description: 'Innerdörr', quantity: 12, unitPrice: 2000, amount: 24000, baseQuantity: 1, adjustment: 0 },
      { itemNumber: 'F-1', description: 'Frakt', quantity: 1, unitPrice: 500, amount: 500, baseQuantity: 1, adjustment: 0 },
    ],
    vatSubtotals: [{ taxableAmount: 24500, vatAmount: 6125, rate: 25 }],
    allowances: 0,
    charges: 0,
    totals: { lines: 24500, withoutVat: 24500, vat: 6125, withVat: 30625, payable: 30625, prepaid: 0, rounding: 0 },
  },
  findings: [{ code: 'KVITT-ANTAL', severity: 'Warning', message: 'Fakturan gäller 12, men beställningen gäller 10.', line: 0 }],
  history: [{ type: 'Registered', user: 'Robin Registrerar', comment: null, at: '2026-12-25T10:00:00Z' }],
  canDecide: true,
  canBeApproved: true,
  ...changes,
});
