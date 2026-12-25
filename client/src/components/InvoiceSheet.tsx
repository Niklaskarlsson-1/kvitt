import type { Finding, InvoiceDetail } from '../api.ts';
import { formatAmount, formatDate, formatMoney, formatOrganisationNumber, formatQuantity } from '../format.ts';

/** Vilken rad i sammanställningen som en regel gäller. Övriga gäller beställningen eller en fakturarad. */
const PLACE: Record<string, string> = {
  'BR-CO-10': 'lines',
  'BR-CO-13': 'withoutVat',
  'BR-CO-17': 'vat',
  'BR-CO-14': 'vat',
  'BR-CO-15': 'withVat',
  'BR-CO-16': 'payable',
};

/** Fakturan som ett papper, där det som inte stämmer är rättat direkt under stället det gäller. */
export function InvoiceSheet({ detail }: { detail: InvoiceDetail }) {
  const { invoice, findings } = detail;
  const { totals, currency } = invoice;
  const at = (place: string) => findings.filter((f) => f.line === null && PLACE[f.code] === place);
  const aboutOrder = findings.filter((f) => f.line === null && !PLACE[f.code]);

  return (
    <div className="sheet">
      <dl className="facts">
        <div>
          <dt>Fakturadatum</dt>
          <dd>{formatDate(invoice.issueDate)}</dd>
        </div>
        {invoice.dueDate && (
          <div>
            <dt>Förfaller</dt>
            <dd>{formatDate(invoice.dueDate)}</dd>
          </div>
        )}
        <div>
          <dt>Beställning</dt>
          <dd className={aboutOrder.length ? 'marked' : ''}>{invoice.orderNumber ?? 'Saknas'}</dd>
        </div>
        {invoice.supplier.organisationNumber && (
          <div>
            <dt>Organisationsnummer</dt>
            <dd>{formatOrganisationNumber(invoice.supplier.organisationNumber)}</dd>
          </div>
        )}
      </dl>
      <Marks findings={aboutOrder} />

      <table className="lines">
        <caption className="visually-hidden">Fakturans rader</caption>
        <thead>
          <tr>
            <th scope="col">Vara</th>
            <th scope="col" className="num wide">Antal</th>
            <th scope="col" className="num wide">Pris</th>
            <th scope="col" className="num">Belopp</th>
          </tr>
        </thead>
        {invoice.lines.map((line, index) => {
          const marks = findings.filter((f) => f.line === index);
          const marked = (...codes: string[]) => (marks.some((f) => codes.includes(f.code)) ? ' marked' : '');
          const price = `${formatAmount(line.unitPrice)}${line.baseQuantity === 1 ? '' : ` per ${formatQuantity(line.baseQuantity)}`}`;
          return (
            <tbody key={index}>
              <tr>
                <th scope="row" className={marked('KVITT-VARA').trim()}>
                  {line.description}
                  <span className="narrow">
                    <span className={marked('KVITT-ANTAL').trim()}>{formatQuantity(line.quantity)}</span> à <span className={marked('KVITT-PRIS').trim()}>{price}</span>
                  </span>
                </th>
                <td className={`num wide${marked('KVITT-ANTAL')}`}>{formatQuantity(line.quantity)}</td>
                <td className={`num wide${marked('KVITT-PRIS')}`}>{price}</td>
                <td className={`num${marked('PEPPOL-EN16931-R120')}`}>{formatAmount(line.amount)}</td>
              </tr>
              {marks.length > 0 && (
                <tr className="marks-row">
                  <td colSpan={4}><Marks findings={marks} /></td>
                </tr>
              )}
            </tbody>
          );
        })}
      </table>

      <dl className="totals">
        <Total label="Radernas summa" value={totals.lines} marks={at('lines')} />
        {invoice.allowances !== 0 && <Total label="Rabatt" value={-invoice.allowances} />}
        {invoice.charges !== 0 && <Total label="Avgifter" value={invoice.charges} />}
        <Total label="Summa utan moms" value={totals.withoutVat} marks={at('withoutVat')} />
        <Total label={vatLabel(detail)} value={totals.vat} marks={at('vat')} />
        <Total label="Summa med moms" value={totals.withVat} marks={at('withVat')} />
        {totals.prepaid !== 0 && <Total label="Redan betalt" value={-totals.prepaid} />}
        {totals.rounding !== 0 && <Total label="Öresavrundning" value={totals.rounding} />}
        <Total label="Att betala" value={totals.payable} currency={currency} marks={at('payable')} />
      </dl>
    </div>
  );
}

function vatLabel({ invoice }: InvoiceDetail) {
  const rates = invoice.vatSubtotals.map((v) => `${formatQuantity(v.rate)} %`);
  return rates.length ? `Moms ${rates.join(' och ')}` : 'Moms';
}

function Total({ label, value, currency, marks = [] }: { label: string; value: number; currency?: string; marks?: Finding[] }) {
  return (
    <div className={currency ? 'payable' : ''}>
      <dt>{label}</dt>
      <dd>
        <span className={marks.length ? 'marked' : ''}>{currency ? formatMoney(value, currency) : formatAmount(value)}</span>
        <Marks findings={marks} />
      </dd>
    </div>
  );
}

function Marks({ findings }: { findings: Finding[] }) {
  return findings.map((f) => (
    <span key={f.code + f.message} className={`mark ${f.severity === 'Error' ? 'bad' : 'warn'}`}>
      <strong>{f.severity === 'Error' ? 'Fel:' : 'Varning:'}</strong> {f.message}
    </span>
  ));
}
