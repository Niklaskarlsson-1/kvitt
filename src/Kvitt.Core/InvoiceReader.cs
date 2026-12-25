using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace Kvitt.Core;

/// <summary>Filen gick inte att läsa som faktura. Meddelandet är skrivet för den som laddade upp den.</summary>
public class InvoiceFormatException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Läser en e-faktura i formatet Peppol BIS Billing 3 (UBL).</summary>
public static class InvoiceReader
{
    public const int MaxCharacters = 1_000_000;

    // Långt över riktiga fakturor. Gränserna gör att uträkningarna aldrig kan bli för stora för decimal.
    private const decimal MaxAmount = 1_000_000_000_000m;
    private const decimal MinBaseQuantity = 0.0001m;
    private const int MaxNumberLength = 100;
    private const int MaxTextLength = 1000;

    private static readonly XNamespace Ubl = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";
    private static readonly XNamespace Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    private static readonly XNamespace Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";

    // Filen kommer utifrån. Utan DTD och resolver kan den inte hämta filer från servern,
    // och inte heller svälla till något enormt när den läses.
    private static readonly XmlReaderSettings SafeSettings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = MaxCharacters,
    };

    public static Invoice Read(Stream file)
    {
        var root = Load(file);
        if (root.Name.LocalName == "CreditNote")
            throw new InvoiceFormatException("Filen är en kreditfaktura. Det stöds inte än.");
        if (root.Name != Ubl + "Invoice")
            throw new InvoiceFormatException("Filen är inte en e-faktura i formatet Peppol BIS Billing 3.");

        var number = Text(root, "fakturanummer", Cbc + "ID");
        if (number.Length > MaxNumberLength) throw new InvoiceFormatException("Fakturanumret är för långt.");

        var currency = Text(root, "fakturans valuta", Cbc + "DocumentCurrencyCode");
        var totals = Element(root, "fakturans summor", Cac + "LegalMonetaryTotal");
        var lines = root.Elements(Cac + "InvoiceLine").Select(ReadLine).ToList();
        if (lines.Count == 0) throw Missing("fakturans rader");

        // Momsen kan anges en gång till i en annan valuta. Den på fakturans valuta är den som räknas.
        var vat = root.Elements(Cac + "TaxTotal")
            .FirstOrDefault(t => (string?)t.Element(Cbc + "TaxAmount")?.Attribute("currencyID") == currency)
            ?? throw Missing("fakturans moms");

        return new Invoice
        {
            Number = number,
            IssueDate = Date(Text(root, "fakturadatum", Cbc + "IssueDate")),
            DueDate = Optional(root, Cbc + "DueDate") is { } due ? Date(due) : null,
            Currency = currency,
            Supplier = ReadParty(root, "leverantörens namn", "AccountingSupplierParty"),
            Buyer = ReadParty(root, "köparens namn", "AccountingCustomerParty"),
            // "NA" är Peppols sätt att säga att beställningsnummer saknas.
            OrderNumber = Optional(root, Cac + "OrderReference", Cbc + "ID") is { } order and not "NA" ? order : null,
            Lines = lines,
            VatSubtotals = vat.Elements(Cac + "TaxSubtotal").Select(ReadVat).ToList(),
            Allowances = SumAdjustments(root, isCharge: false),
            Charges = SumAdjustments(root, isCharge: true),
            Totals = new InvoiceTotals(
                Lines: Amount(totals, "radernas summa", Cbc + "LineExtensionAmount"),
                WithoutVat: Amount(totals, "summa utan moms", Cbc + "TaxExclusiveAmount"),
                Vat: Amount(vat, "momsbelopp", Cbc + "TaxAmount"),
                WithVat: Amount(totals, "summa med moms", Cbc + "TaxInclusiveAmount"),
                Payable: Amount(totals, "belopp att betala", Cbc + "PayableAmount"),
                Prepaid: OptionalAmount(totals, Cbc + "PrepaidAmount") ?? 0,
                Rounding: OptionalAmount(totals, Cbc + "PayableRoundingAmount") ?? 0),
        };
    }

    private static XElement Load(Stream file)
    {
        try
        {
            using var reader = XmlReader.Create(file, SafeSettings);
            return XDocument.Load(reader).Root!;
        }
        catch (XmlException e)
        {
            throw new InvoiceFormatException("Filen går inte att läsa. Den är skadad, för stor eller inte en XML-fil.", e);
        }
    }

    private static InvoiceLine ReadLine(XElement line)
    {
        var baseQuantity = OptionalAmount(line, Cac + "Price", Cbc + "BaseQuantity") ?? 1;
        if (baseQuantity < MinBaseQuantity)
            throw new InvoiceFormatException("Antalet som priset gäller för måste vara större än noll.");
        return new InvoiceLine(
            ItemNumber: Optional(line, Cac + "Item", Cac + "SellersItemIdentification", Cbc + "ID"),
            Description: Text(line, "radens beskrivning", Cac + "Item", Cbc + "Name"),
            Quantity: Amount(line, "radens antal", Cbc + "InvoicedQuantity"),
            UnitPrice: Amount(line, "radens pris", Cac + "Price", Cbc + "PriceAmount"),
            Amount: Amount(line, "radens belopp", Cbc + "LineExtensionAmount"),
            BaseQuantity: baseQuantity,
            Adjustment: SumAdjustments(line, isCharge: true) - SumAdjustments(line, isCharge: false));
    }

    private static VatSubtotal ReadVat(XElement subtotal) => new(
        TaxableAmount: Amount(subtotal, "belopp som momsen räknas på", Cbc + "TaxableAmount"),
        VatAmount: Amount(subtotal, "momsbelopp", Cbc + "TaxAmount"),
        // Momsfria kategorier kan sakna procentsats.
        Rate: OptionalAmount(subtotal, Cac + "TaxCategory", Cbc + "Percent") ?? 0);

    private static Party ReadParty(XElement root, string what, string element)
    {
        XName[] legalEntity = [Cac + element, Cac + "Party", Cac + "PartyLegalEntity"];
        return new Party(
            Text(root, what, [.. legalEntity, Cbc + "RegistrationName"]),
            Optional(root, [.. legalEntity, Cbc + "CompanyID"]));
    }

    private static decimal SumAdjustments(XElement parent, bool isCharge) =>
        parent.Elements(Cac + "AllowanceCharge")
            .Where(a => (Optional(a, Cbc + "ChargeIndicator") is "true" or "1") == isCharge)
            .Sum(a => Amount(a, "rabatt eller avgift", Cbc + "Amount"));

    // ---------- Hjälpare: hämta ett värde längs en väg i filen ----------

    private static XElement? Find(XElement start, params XName[] path)
    {
        XElement? current = start;
        foreach (var name in path) current = current?.Element(name);
        return current;
    }

    private static XElement Element(XElement start, string what, params XName[] path) =>
        Find(start, path) ?? throw Missing(what);

    private static string? Optional(XElement start, params XName[] path)
    {
        if (Find(start, path)?.Value.Trim() is not { Length: > 0 } value) return null;
        return value.Length <= MaxTextLength ? value : throw new InvoiceFormatException("En uppgift i filen är för lång.");
    }

    private static string Text(XElement start, string what, params XName[] path) =>
        Optional(start, path) ?? throw Missing(what);

    private static decimal Amount(XElement start, string what, params XName[] path) =>
        OptionalAmount(start, path) ?? throw Missing(what);

    private static decimal? OptionalAmount(XElement start, params XName[] path)
    {
        if (Optional(start, path) is not { } text) return null;
        // I filen är decimaltecknet alltid punkt, oavsett datorns språk.
        const NumberStyles style = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
        return decimal.TryParse(text, style, CultureInfo.InvariantCulture, out var number) && Math.Abs(number) <= MaxAmount
            ? number
            : throw new InvoiceFormatException($"\"{text}\" är inte ett giltigt belopp.");
    }

    private static DateOnly Date(string text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw new InvoiceFormatException($"\"{text}\" är inte ett giltigt datum.");

    private static InvoiceFormatException Missing(string what) => new($"Filen saknar {what}.");
}
