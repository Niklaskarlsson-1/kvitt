import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { api, type Me, type NewOrder } from '../api.ts';
import { ErrorNote } from '../components/ErrorNote.tsx';
import { formatMoney, formatOrganisationNumber, formatQuantity } from '../format.ts';

export function OrdersPage({ me }: { me: Me }) {
  const { data: orders, error } = useQuery({ queryKey: ['orders'], queryFn: api.orders });

  return (
    <div className="page">
      <title>Beställningar – Kvitt</title>
      <h1>Beställningar</h1>
      <p className="lead">Fakturorna jämförs med det som står här.</p>
      <ErrorNote error={error} />
      {orders?.length === 0 && <p>Inga beställningar än.</p>}
      <div className="orders">
        {orders?.map((order) => (
          <section key={order.id} className="sheet" aria-labelledby={`order-${order.id}`}>
            <h2 id={`order-${order.id}`}>{order.number}</h2>
            <p className="subtitle">{order.supplierName}, {formatOrganisationNumber(order.supplierOrganisationNumber)}</p>
            <table className="lines">
              <caption className="visually-hidden">Rader på beställning {order.number}</caption>
              <thead>
                <tr>
                  <th scope="col">Vara</th>
                  <th scope="col" className="num">Antal</th>
                  <th scope="col" className="num">Pris</th>
                </tr>
              </thead>
              <tbody>
                {order.lines.map((line, i) => (
                  <tr key={i}>
                    <th scope="row">{line.description}</th>
                    <td className="num">{formatQuantity(line.quantity)}</td>
                    <td className="num">{formatMoney(line.unitPrice, order.currency)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </section>
        ))}
      </div>
      {me.role === 'Admin' && <OrderForm />}
    </div>
  );
}

const emptyLine = () => ({ key: crypto.randomUUID(), itemNumber: '', description: '', quantity: '', unitPrice: '' });
/** Tar emot både 49,90 och 49.90. */
const toNumber = (text: string) => Number(text.replace(/\s/g, '').replace(',', '.'));
const NUMBER_PATTERN = '\\s*\\d[\\d\\s]*([.,]\\d+)?\\s*';

function OrderForm() {
  const client = useQueryClient();
  const [head, setHead] = useState({ number: '', supplierName: '', supplierOrganisationNumber: '' });
  const [lines, setLines] = useState([emptyLine()]);
  const create = useMutation({
    mutationFn: (order: NewOrder) => api.createOrder(order),
    onSuccess: () => {
      setHead({ number: '', supplierName: '', supplierOrganisationNumber: '' });
      setLines([emptyLine()]);
      return client.invalidateQueries({ queryKey: ['orders'] });
    },
  });

  const change = (key: string, field: string, value: string) =>
    setLines((all) => all.map((line) => (line.key === key ? { ...line, [field]: value } : line)));

  const onSubmit = (e: FormEvent) => {
    e.preventDefault();
    create.mutate({
      ...head,
      currency: 'SEK',
      lines: lines.map((l) => ({ itemNumber: l.itemNumber, description: l.description, quantity: toNumber(l.quantity), unitPrice: toNumber(l.unitPrice) })),
    });
  };

  return (
    <form className="form" onSubmit={onSubmit} aria-labelledby="new-order">
      <h2 id="new-order">Lägg till en beställning</h2>
      <div className="row">
        <label className="field">
          <span>Beställningsnummer</span>
          <input required maxLength={100} value={head.number} onChange={(e) => setHead({ ...head, number: e.target.value })} />
        </label>
        <label className="field">
          <span>Leverantör</span>
          <input required maxLength={200} value={head.supplierName} onChange={(e) => setHead({ ...head, supplierName: e.target.value })} />
        </label>
        <label className="field">
          <span>Organisationsnummer</span>
          <input required pattern="\d{6}-?\d{4}" title="Tio siffror, till exempel 559999-0001" inputMode="numeric" value={head.supplierOrganisationNumber} onChange={(e) => setHead({ ...head, supplierOrganisationNumber: e.target.value })} />
        </label>
      </div>
      {lines.map((line, i) => (
        <fieldset key={line.key} className="row order-line">
          <legend>Rad {i + 1}</legend>
          <label className="field">
            <span>Artikelnummer</span>
            <input required maxLength={100} value={line.itemNumber} onChange={(e) => change(line.key, 'itemNumber', e.target.value)} />
          </label>
          <label className="field">
            <span>Vara</span>
            <input required maxLength={200} value={line.description} onChange={(e) => change(line.key, 'description', e.target.value)} />
          </label>
          <label className="field">
            <span>Antal</span>
            <input required pattern={NUMBER_PATTERN} title="Ett tal, till exempel 10" inputMode="decimal" value={line.quantity} onChange={(e) => change(line.key, 'quantity', e.target.value)} />
          </label>
          <label className="field">
            <span>Pris i kronor</span>
            <input required pattern={NUMBER_PATTERN} title="Ett belopp, till exempel 49,90" inputMode="decimal" value={line.unitPrice} onChange={(e) => change(line.key, 'unitPrice', e.target.value)} />
          </label>
          {lines.length > 1 && (
            <button type="button" className="link" onClick={() => setLines((all) => all.filter((l) => l.key !== line.key))}>
              Ta bort rad {i + 1}
            </button>
          )}
        </fieldset>
      ))}
      <div className="buttons">
        <button className="button" disabled={create.isPending}>Spara beställningen</button>
        <button type="button" className="button plain" onClick={() => setLines((all) => [...all, emptyLine()])}>Lägg till en rad</button>
      </div>
      {create.isSuccess && <p role="status">Beställningen är sparad.</p>}
      <ErrorNote error={create.error} />
    </form>
  );
}
