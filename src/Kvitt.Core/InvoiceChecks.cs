using System.Globalization;

namespace Kvitt.Core;

/// <summary>Kontrollerna. De läser bara fakturan och ändrar ingenting.</summary>
public static class InvoiceChecks
{
    // Samma marginaler som i Peppols regler: avrundning ska inte stoppa en riktig faktura.
    private const decimal LineTolerance = 0.02m;
    private const decimal VatTolerance = 1m;

    private static readonly CultureInfo Swedish = CultureInfo.GetCultureInfo("sv-SE");

    /// <summary>Kör alla kontroller.</summary>
    /// <param name="order">Beställningen som fakturan hänvisar till, om den finns.</param>
    /// <param name="alreadyRegistered">Om samma faktura från samma leverantör redan finns.</param>
    public static IReadOnlyList<Finding> Run(Invoice invoice, PurchaseOrder? order, bool alreadyRegistered) =>
        [.. CheckTotals(invoice), .. CheckVat(invoice), .. CheckDuplicate(invoice, alreadyRegistered), .. CheckOrder(invoice, order)];

    public static bool CanBeApproved(IEnumerable<Finding> findings) =>
        findings.All(f => f.Severity != Severity.Error);

    public static IEnumerable<Finding> CheckTotals(Invoice invoice)
    {
        var totals = invoice.Totals;

        foreach (var line in invoice.Lines)
        {
            var expected = line.Quantity * line.UnitPrice / line.BaseQuantity + line.Adjustment;
            if (Math.Abs(line.Amount - expected) > LineTolerance)
                yield return Error("PEPPOL-EN16931-R120", $"Raden \"{line.Description}\"", line.Amount, expected, invoice);
        }

        var lines = invoice.Lines.Sum(l => l.Amount);
        if (totals.Lines != Round(lines))
            yield return Error("BR-CO-10", "Radernas summa", totals.Lines, lines, invoice);

        var withoutVat = totals.Lines + invoice.Charges - invoice.Allowances;
        if (totals.WithoutVat != Round(withoutVat))
            yield return Error("BR-CO-13", "Summan utan moms", totals.WithoutVat, withoutVat, invoice);

        var withVat = totals.WithoutVat + totals.Vat;
        if (totals.WithVat != Round(withVat))
            yield return Error("BR-CO-15", "Summan med moms", totals.WithVat, withVat, invoice);

        var payable = totals.WithVat - totals.Prepaid + totals.Rounding;
        if (totals.Payable != Round(payable))
            yield return Error("BR-CO-16", "Beloppet att betala", totals.Payable, payable, invoice);
    }

    public static IEnumerable<Finding> CheckVat(Invoice invoice)
    {
        foreach (var vat in invoice.VatSubtotals)
        {
            var expected = Round(vat.TaxableAmount * vat.Rate / 100);
            if (Math.Abs(vat.VatAmount - expected) >= VatTolerance)
                yield return Error("BR-CO-17", $"Momsen på {vat.Rate.ToString("0.##", Swedish)} %", vat.VatAmount, expected, invoice);
        }

        var total = invoice.VatSubtotals.Sum(v => v.VatAmount);
        if (invoice.Totals.Vat != Round(total))
            yield return Error("BR-CO-14", "Den totala momsen", invoice.Totals.Vat, total, invoice);
    }

    public static IEnumerable<Finding> CheckDuplicate(Invoice invoice, bool alreadyRegistered)
    {
        if (alreadyRegistered)
            yield return new("KVITT-DUBBLETT", Severity.Error, $"Faktura {invoice.Number} från {invoice.Supplier.Name} finns redan.");
    }

    public static IEnumerable<Finding> CheckOrder(Invoice invoice, PurchaseOrder? order)
    {
        if (invoice.OrderNumber is null)
        {
            yield return Warning("KVITT-ORDER", "Fakturan anger inget beställningsnummer.");
            yield break;
        }
        if (order is null)
        {
            yield return Warning("KVITT-ORDER", $"Beställning {invoice.OrderNumber} finns inte.");
            yield break;
        }
        if (!OrganisationNumber.AreSame(invoice.Supplier.OrganisationNumber, order.SupplierOrganisationNumber))
        {
            yield return Warning("KVITT-LEVERANTÖR", $"Beställning {order.Number} gäller en annan leverantör än {invoice.Supplier.Name}.");
            yield break;
        }
        if (invoice.Currency != order.Currency)
        {
            yield return Warning("KVITT-VALUTA", $"Fakturan är i {invoice.Currency}, men beställningen är i {order.Currency}.");
            yield break;
        }

        // Samma vara kan stå på flera rader. Antalet jämförs därför per vara.
        foreach (var item in invoice.Lines.GroupBy(line => FindOrderLine(line, order)))
        {
            if (item.Key is not { } ordered)
            {
                foreach (var line in item)
                    yield return Warning("KVITT-VARA", $"\"{line.Description}\" finns inte på beställningen.");
                continue;
            }

            var quantity = item.Sum(line => line.Quantity);
            if (quantity != ordered.Quantity)
                yield return Warning("KVITT-ANTAL", $"Fakturan gäller {Number(quantity)} {ordered.Description}, men beställningen gäller {Number(ordered.Quantity)}.");

            foreach (var price in item.Select(line => line.UnitPrice / line.BaseQuantity).Distinct().Where(p => p != ordered.UnitPrice))
                yield return Warning("KVITT-PRIS", $"{ordered.Description} kostar {Money(price, invoice)} på fakturan, men {Money(ordered.UnitPrice, invoice)} på beställningen.");
        }
    }

    private static OrderLine? FindOrderLine(InvoiceLine line, PurchaseOrder order) =>
        line.ItemNumber is null
            ? order.Lines.FirstOrDefault(o => string.Equals(o.Description, line.Description, StringComparison.OrdinalIgnoreCase))
            : order.Lines.FirstOrDefault(o => o.ItemNumber == line.ItemNumber);

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static Finding Error(string code, string what, decimal stated, decimal expected, Invoice invoice) =>
        new(code, Severity.Error, $"{what} är {Money(stated, invoice)}, men ska vara {Money(expected, invoice)}.");

    private static Finding Warning(string code, string message) => new(code, Severity.Warning, message);

    private static string Money(decimal value, Invoice invoice) => $"{value.ToString("N2", Swedish)} {invoice.Currency}";

    private static string Number(decimal value) => value.ToString("#,0.###", Swedish);
}
