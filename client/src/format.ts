import type { InvoiceSummary, Role, Status } from './api.ts';

const amount = new Intl.NumberFormat('sv-SE', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const quantity = new Intl.NumberFormat('sv-SE', { maximumFractionDigits: 3 });
const date = new Intl.DateTimeFormat('sv-SE', { day: 'numeric', month: 'long', year: 'numeric' });
const time = new Intl.DateTimeFormat('sv-SE', { day: 'numeric', month: 'long', hour: '2-digit', minute: '2-digit' });

export const formatAmount = (value: number) => amount.format(value);
export const formatQuantity = (value: number) => quantity.format(value);
export const formatMoney = (value: number, currency: string) => `${amount.format(value)} ${currency === 'SEK' ? 'kr' : currency}`;
export const formatDate = (iso: string) => date.format(new Date(`${iso}T12:00:00`));
export const formatTime = (iso: string) => time.format(new Date(iso));
export const formatOrganisationNumber = (value: string) => (/^\d{10}$/.test(value) ? `${value.slice(0, 6)}-${value.slice(6)}` : value);

export const ROLE: Record<Role, string> = { Registrar: 'Registrerar', Approver: 'Godkänner', Admin: 'Administrerar' };
export const STATUS: Record<Status, string> = { Pending: 'Väntar', Approved: 'Godkänd', Rejected: 'Nekad' };

/** Det viktigaste om fakturan med ett par ord. */
export function verdict({ status, errors, warnings }: Pick<InvoiceSummary, 'status' | 'errors' | 'warnings'>): { text: string; tone: 'bad' | 'warn' | 'good' | 'quiet' } {
  if (status !== 'Pending') return { text: STATUS[status], tone: 'quiet' };
  if (errors > 0) return { text: `${errors} fel`, tone: 'bad' };
  if (warnings > 0) return { text: warnings === 1 ? '1 varning' : `${warnings} varningar`, tone: 'warn' };
  return { text: 'Stämmer', tone: 'good' };
}
