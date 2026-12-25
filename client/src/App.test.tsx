import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test } from 'vitest';
import { detail, fakeServer, me, open } from './test/server.tsx';

const NONE = { 'GET /invoices': { body: [] } };

test('en besökare startar demon utan konto', async () => {
  let signedIn = false;
  fakeServer({
    ...NONE,
    'GET /auth/me': () => (signedIn ? { body: me({ role: 'Registrar' }) } : { status: 401 }),
    'POST /demo': () => ((signedIn = true), {}),
  });
  open();

  await userEvent.click(await screen.findByRole('button', { name: 'Prova med exempelfakturor' }));

  expect(await screen.findByRole('heading', { name: 'Fakturor' })).toBeVisible();
  expect(screen.getByRole('button', { name: /För många dörrar/ })).toBeVisible();
});

test('fel lösenord ger en förklaring och behåller e-posten', async () => {
  fakeServer({ 'GET /auth/me': { status: 401 }, 'POST /auth/login': { status: 401, body: { detail: 'Fel e-post eller lösenord.' } } });
  open();

  await userEvent.click(await screen.findByText('Logga in', { selector: 'summary' }));
  await userEvent.type(screen.getByLabelText('E-post'), 'kim@exempel.test');
  await userEvent.type(screen.getByLabelText('Lösenord'), 'fel');
  await userEvent.click(screen.getByRole('button', { name: 'Logga in' }));

  expect(await screen.findByRole('alert')).toHaveTextContent('Fel e-post eller lösenord.');
  expect(screen.getByLabelText('E-post')).toHaveValue('kim@exempel.test');
});

test('ett valt exempel laddas upp och öppnas', async () => {
  const calls = fakeServer({
    ...NONE,
    'GET /auth/me': { body: me({ role: 'Registrar' }) },
    'POST /invoices': { status: 201, body: { id: 'i1' } },
    'GET /invoices/i1': { body: detail({ canDecide: false }) },
  });
  open();

  await userEvent.click(await screen.findByRole('button', { name: /För många dörrar/ }));

  expect(await screen.findByRole('heading', { name: 'Påhittade Dörrar AB' })).toHaveFocus();
  expect(calls.find((c) => c.method === 'POST')?.body).toContain('2027-102');
});

test('exempel som redan ligger i listan visas inte igen', async () => {
  const invoice = { id: 'i1', number: '2027-102', supplier: 'Dörrar AB', issueDate: '2027-01-15', dueDate: null, payable: 1, currency: 'SEK', status: 'Pending', registeredAt: '', errors: 0, warnings: 1 };
  fakeServer({ 'GET /invoices': { body: [invoice] }, 'GET /auth/me': { body: me({ role: 'Registrar' }) } });
  open();

  expect(await screen.findByRole('button', { name: /Allt stämmer/ })).toBeVisible();
  expect(screen.queryByRole('button', { name: /För många dörrar/ })).toBeNull();
});

test('en dubblett förklaras där man laddar upp', async () => {
  fakeServer({ ...NONE, 'GET /auth/me': { body: me({ role: 'Registrar' }) }, 'POST /invoices': { status: 409, body: { detail: 'Faktura 1 finns redan.' } } });
  open();

  await userEvent.upload(await screen.findByLabelText(/egen e-faktura/), new File(['<x/>'], 'faktura.xml', { type: 'text/xml' }));

  expect(await screen.findByRole('alert')).toHaveTextContent('Faktura 1 finns redan.');
});

test('felet står vid raden det gäller', async () => {
  fakeServer({ ...NONE, 'GET /auth/me': { body: me() }, 'GET /invoices/i1': { body: detail() } });
  open('/faktura/i1');

  const mark = await screen.findByText(/men beställningen gäller 10/);
  const group = mark.closest('tbody')!;
  expect(within(group).getByRole('rowheader', { name: /Innerdörr/ })).toBeVisible();
  expect(within(group).queryByText('Frakt')).toBeNull();
});

test('en okänd regel visas ändå', async () => {
  const findings = [{ code: 'NY-REGEL', severity: 'Error' as const, message: 'Något nytt är fel.', line: null }];
  fakeServer({ ...NONE, 'GET /auth/me': { body: me() }, 'GET /invoices/i1': { body: detail({ findings }) } });
  open('/faktura/i1');

  expect(await screen.findByText('Något nytt är fel.')).toBeVisible();
});

test('godkänna visar vem som godkände', async () => {
  let done = false;
  const decided = detail({ status: 'Approved', canDecide: false, history: [...detail().history, { type: 'Approved', user: 'Charlie Chef', comment: null, at: '2026-12-25T11:00:00Z' }] });
  fakeServer({ ...NONE, 'GET /auth/me': { body: me() }, 'GET /invoices/i1': () => ({ body: done ? decided : detail() }), 'POST /invoices/i1/approve': () => ((done = true), {}) });
  open('/faktura/i1');

  await userEvent.click(await screen.findByRole('button', { name: 'Godkänn' }));

  expect(await screen.findByRole('status')).toHaveTextContent('Godkänd av Charlie Chef');
  expect(screen.getByRole('status')).toHaveFocus();
  expect(screen.queryByRole('button', { name: 'Neka' })).toBeNull();
});

test('neka kräver en anledning', async () => {
  const calls = fakeServer({ ...NONE, 'GET /auth/me': { body: me() }, 'GET /invoices/i1': { body: detail() }, 'POST /invoices/i1/reject': {} });
  open('/faktura/i1');

  await userEvent.click(await screen.findByRole('button', { name: 'Neka' }));
  const submit = screen.getByRole('button', { name: 'Neka fakturan' });
  expect(submit).toBeDisabled();
  await userEvent.type(screen.getByLabelText('Varför nekas fakturan?'), 'För många dörrar');
  await userEvent.click(submit);

  await waitFor(() => expect(calls).toContainEqual({ method: 'POST', path: '/invoices/i1/reject', body: '{"comment":"För många dörrar"}' }));
});

test('fel summa går bara att neka', async () => {
  fakeServer({ ...NONE, 'GET /auth/me': { body: me() }, 'GET /invoices/i1': { body: detail({ canBeApproved: false }) } });
  open('/faktura/i1');

  expect(await screen.findByRole('button', { name: 'Neka' })).toBeVisible();
  expect(screen.queryByRole('button', { name: 'Godkänn' })).toBeNull();
});

test('den som registrerat får en förklaring och kan byta roll i demon', async () => {
  let role: 'Admin' | 'Approver' = 'Admin';
  fakeServer({
    ...NONE,
    'GET /auth/me': () => ({ body: me({ role }) }),
    'GET /invoices/i1': () => ({ body: detail({ canDecide: role === 'Approver' }) }),
    'POST /demo/role/Approver': () => ((role = 'Approver'), {}),
  });
  open('/faktura/i1');

  expect(await screen.findByText(/Du har registrerat fakturan själv/)).toBeVisible();
  await userEvent.click(screen.getByRole('button', { name: 'Fortsätt som Charlie Chef' }));

  expect(await screen.findByRole('button', { name: 'Godkänn' })).toBeVisible();
  expect(screen.queryByRole('link', { name: 'Användare' })).toBeNull();
});

test('en beställning kan skrivas med decimalkomma', async () => {
  const calls = fakeServer({ 'GET /auth/me': { body: me({ role: 'Admin' }) }, 'GET /orders': { body: [] }, 'POST /orders': { status: 201, body: { id: 'o1' } } });
  open('/bestallningar');

  for (const [label, value] of [['Beställningsnummer', 'B-1'], ['Leverantör', 'Dörrar AB'], ['Organisationsnummer', '559999-0001'], ['Artikelnummer', 'D-1'], ['Vara', 'Dörr'], ['Antal', '1 000'], ['Pris i kronor', '49,90']])
    await userEvent.type(await screen.findByLabelText(label), value);
  await userEvent.click(screen.getByRole('button', { name: 'Spara beställningen' }));

  expect(await screen.findByText('Beställningen är sparad.')).toBeVisible();
  expect(JSON.parse(calls.find((c) => c.method === 'POST')!.body as string).lines).toEqual([{ itemNumber: 'D-1', description: 'Dörr', quantity: 1000, unitPrice: 49.9 }]);
});

test('efter utloggning börjar en ny demo på fakturalistan', async () => {
  let signedIn = true;
  fakeServer({
    ...NONE,
    'GET /auth/me': () => (signedIn ? { body: me() } : { status: 401 }),
    'GET /invoices/i1': { body: detail() },
    'POST /auth/logout': () => ((signedIn = false), {}),
    'POST /demo': () => ((signedIn = true), {}),
  });
  open('/faktura/i1');

  await userEvent.click(await screen.findByRole('button', { name: 'Avsluta' }));
  await userEvent.click(await screen.findByRole('button', { name: 'Prova med exempelfakturor' }));

  expect(await screen.findByRole('heading', { level: 1, name: 'Fakturor' })).toBeVisible();
});

test('om servern inte svarar visas ett begripligt fel', async () => {
  fakeServer({});
  open();
  expect(await screen.findByRole('alert')).toHaveTextContent('Det gick inte att nå servern');
});
