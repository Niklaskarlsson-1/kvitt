import { useQuery } from '@tanstack/react-query';
import { useEffect, useRef, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { api, type InvoiceSummary, type Me } from '../api.ts';
import { Decision } from '../components/Decision.tsx';
import { ErrorNote } from '../components/ErrorNote.tsx';
import { InvoiceSheet } from '../components/InvoiceSheet.tsx';
import { Upload } from '../components/Upload.tsx';
import { formatMoney, formatTime, verdict } from '../format.ts';

const FILTERS = [
  { label: 'Väntar', match: (i: InvoiceSummary) => i.status === 'Pending' },
  { label: 'Avgjorda', match: (i: InvoiceSummary) => i.status !== 'Pending' },
  { label: 'Alla', match: () => true },
];

export function InvoicesPage({ me }: { me: Me }) {
  const { id } = useParams();
  const { data: invoices, error } = useQuery({ queryKey: ['invoices'], queryFn: api.invoices });
  const [filter, setFilter] = useState(FILTERS[2]);
  const mayUpload = me.role !== 'Approver';
  const shown = invoices?.filter(filter.match) ?? [];

  return (
    <div className={`desk${id ? ' has-invoice' : ''}`}>
      <div className="index">
        {id ? <h2>Fakturor</h2> : <h1>Fakturor</h1>}
        <ErrorNote error={error} />
        {invoices && invoices.length > 0 && (
          <>
            <div className="filters" role="group" aria-label="Visa">
              {FILTERS.map((f) => (
                <button key={f.label} aria-pressed={f === filter} onClick={() => setFilter(f)}>
                  {f.label} {invoices.filter(f.match).length}
                </button>
              ))}
            </div>
            {shown.length === 0 && <p>Inga fakturor här.</p>}
            <ul className="invoice-list">
              {shown.map((i) => {
                const { text, tone } = verdict(i);
                return (
                  <li key={i.id}>
                    <Link to={`/faktura/${i.id}`} aria-current={i.id === id ? 'page' : undefined}>
                      <span className="supplier">{i.supplier}</span>
                      <span className="num">{formatMoney(i.payable, i.currency)}</span>
                      <span className="number">{i.number}</span>
                      <span className={`verdict ${tone}`}>{text}</span>
                    </Link>
                  </li>
                );
              })}
            </ul>
          </>
        )}
        {invoices?.length === 0 && !mayUpload && <p>Inga fakturor än. De dyker upp här när någon har lagt in dem.</p>}
        {invoices && mayUpload && <Upload isDemo={me.isDemo} registered={invoices.filter((i) => i.status !== 'Rejected').map((i) => i.number)} />}
      </div>
      {id && <InvoiceView key={id} id={id} me={me} />}
    </div>
  );
}

function InvoiceView({ id, me }: { id: string; me: Me }) {
  const { data: detail, error, isPending } = useQuery({ queryKey: ['invoice', id], queryFn: () => api.invoice(id) });
  const heading = useRef<HTMLHeadingElement>(null);
  const loaded = !!detail;

  // Flytta skärmläsaren och tangentbordet till fakturan när den öppnas.
  useEffect(() => {
    if (loaded) heading.current?.focus({ preventScroll: matchMedia('(min-width: 900px)').matches });
  }, [loaded]);

  return (
    <article className="invoice">
      <Link className="back" to="/">Alla fakturor</Link>
      {isPending && <p role="status">Hämtar fakturan…</p>}
      <ErrorNote error={error} />
      {detail && (
        <>
          <title>{`Faktura ${detail.invoice.number} – Kvitt`}</title>
          <h1 ref={heading} tabIndex={-1}>{detail.invoice.supplier.name}</h1>
          <p className="subtitle">Faktura {detail.invoice.number} till {detail.invoice.buyer.name}</p>
          {detail.findings.length === 0 && <p className="all-good">Fakturan stämmer med beställningen, och summorna är rätt.</p>}
          <InvoiceSheet detail={detail} />
          <Decision detail={detail} me={me} />
          <section className="history">
            <h2>Historik</h2>
            <ol>
              {detail.history.map((h) => (
                <li key={h.at + h.type}>
                  {{ Registered: 'Registrerad', Approved: 'Godkänd', Rejected: 'Nekad' }[h.type]} av {h.user}, {formatTime(h.at)}
                </li>
              ))}
            </ol>
            <a href={`/api/invoices/${id}/file`}>Ladda ner originalfilen</a>
          </section>
        </>
      )}
    </article>
  );
}
