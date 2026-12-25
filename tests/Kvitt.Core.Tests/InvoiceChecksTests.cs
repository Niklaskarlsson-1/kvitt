namespace Kvitt.Core.Tests;

public class InvoiceChecksTests
{
    private static readonly Invoice Correct = Examples.Read("korrekt");

    private static string[] Codes(Invoice invoice, PurchaseOrder? order = null, bool alreadyRegistered = false) =>
        [.. InvoiceChecks.Run(invoice, order ?? Examples.Order, alreadyRegistered).Select(f => f.Code)];

    private static Invoice WithLine(int index, Func<InvoiceLine, InvoiceLine> change) =>
        Correct with { Lines = [.. Correct.Lines.Select((line, i) => i == index ? change(line) : line)] };

    private static Invoice WithTotals(Func<InvoiceTotals, InvoiceTotals> change) =>
        Correct with { Totals = change(Correct.Totals) };

    [Fact]
    public void A_correct_invoice_has_no_findings() => Assert.Empty(Codes(Correct));

    // ---------- Exempelfilerna ----------

    [Theory]
    [InlineData("fel-summa", "BR-CO-10", "Radernas summa är 22 997,00 SEK, men ska vara 21 997,00 SEK.")]
    [InlineData("fel-moms", "BR-CO-17", "Momsen på 25 % är 5 599,25 SEK, men ska vara 5 499,25 SEK.")]
    public void Wrong_sums_stop_the_invoice(string file, string code, string message)
    {
        var finding = Assert.Single(InvoiceChecks.Run(Examples.Read(file), Examples.Order, false));

        Assert.Equal(code, finding.Code);
        // Tusental skiljs åt med hårt mellanslag.
        Assert.Equal(message, finding.Message.Replace('\u00a0', ' '));
        Assert.False(InvoiceChecks.CanBeApproved([finding]));
    }

    [Fact]
    public void Wrong_quantity_is_a_warning_the_approver_decides_on()
    {
        var finding = Assert.Single(InvoiceChecks.Run(Examples.Read("fel-antal"), Examples.Order, false));

        Assert.Equal("Fakturan gäller 12 Innerdörr vit 9x21, men beställningen gäller 10.", finding.Message);
        Assert.True(InvoiceChecks.CanBeApproved([finding]));
    }

    [Fact]
    public void Unknown_order_is_a_warning()
    {
        var finding = Assert.Single(InvoiceChecks.Run(Examples.Read("okand-bestallning"), null, false));

        Assert.Equal("Beställning B-9999 finns inte.", finding.Message);
        Assert.Equal(Severity.Warning, finding.Severity);
    }

    // ---------- Summor ----------

    [Fact]
    public void Line_amount_must_match_quantity_and_price()
    {
        // Antal och pris stämmer med beställningen, men radens belopp är för högt.
        var invoice = WithLine(0, line => line with { Amount = 24000m }) with
        {
            VatSubtotals = [new(25997m, 6499.25m, 25)],
            Totals = new(25997m, 25997m, 6499.25m, 32496.25m, 32496.25m),
        };

        Assert.Equal(["PEPPOL-EN16931-R120"], Codes(invoice));
    }

    [Theory]
    [InlineData(20000.02, true)]
    [InlineData(20000.03, false)]
    public void Line_amount_may_differ_by_two_ore(decimal amount, bool allowed) =>
        Assert.Equal(allowed, !Codes(WithLine(0, line => line with { Amount = amount })).Contains("PEPPOL-EN16931-R120"));

    [Fact]
    public void Price_can_be_per_hundred_and_a_line_can_have_a_discount()
    {
        var invoice = WithLine(1, line => line with { UnitPrice = 5090m, BaseQuantity = 100, Adjustment = -30m });

        Assert.DoesNotContain("PEPPOL-EN16931-R120", Codes(invoice));
    }

    [Fact]
    public void Discounts_and_charges_count_towards_the_sum()
    {
        var invoice = Correct with
        {
            Allowances = 1000m,
            Charges = 100m,
            VatSubtotals = [new(21097m, 5274.25m, 25)],
            Totals = new(21997m, 21097m, 5274.25m, 26371.25m, 26371.25m),
        };

        Assert.Empty(Codes(invoice));
        Assert.Contains("BR-CO-13", Codes(invoice with { Allowances = 999m }));
    }

    [Fact]
    public void One_ore_wrong_is_found()
    {
        Assert.Equal(["BR-CO-10", "BR-CO-13"], Codes(WithTotals(t => t with { Lines = t.Lines + 0.01m })));
        Assert.Equal(["BR-CO-15", "BR-CO-16"], Codes(WithTotals(t => t with { WithVat = t.WithVat + 0.01m })));
        Assert.Equal(["BR-CO-16"], Codes(WithTotals(t => t with { Payable = t.Payable + 0.01m })));
    }

    [Fact]
    public void Prepaid_amount_is_subtracted() =>
        Assert.Empty(Codes(WithTotals(t => t with { Prepaid = 7000m, Payable = 20496m })));

    // ---------- Moms ----------

    [Theory]
    [InlineData(5500.24, true)]
    [InlineData(5500.25, false)]
    public void Vat_may_differ_by_less_than_one_krona(decimal vat, bool allowed)
    {
        var invoice = Correct with { VatSubtotals = [new(21997m, vat, 25)] };

        Assert.Equal(allowed, !Codes(invoice).Contains("BR-CO-17"));
    }

    [Fact]
    public void Several_vat_rates_are_added_up()
    {
        var invoice = Correct with
        {
            VatSubtotals = [new(20000m, 5000m, 25), new(1997m, 239.64m, 12)],
            Totals = new(21997m, 21997m, 5239.64m, 27236.64m, 27236.64m),
        };

        Assert.Empty(Codes(invoice));
        Assert.Equal(["BR-CO-14"], Codes(invoice with { VatSubtotals = [invoice.VatSubtotals[0]] }));
    }

    // ---------- Dubblett ----------

    [Fact]
    public void A_duplicate_cannot_be_approved()
    {
        var findings = InvoiceChecks.Run(Correct, Examples.Order, alreadyRegistered: true);

        Assert.Equal("Faktura 2027-101 från Påhittade Dörrar AB finns redan.", Assert.Single(findings).Message);
        Assert.False(InvoiceChecks.CanBeApproved(findings));
    }

    // ---------- Beställning ----------

    [Fact]
    public void Order_must_belong_to_the_supplier() =>
        Assert.Equal(["KVITT-LEVERANTÖR"], Codes(Correct, Examples.Order with { SupplierOrganisationNumber = "559999-0002" }));

    [Fact]
    public void Missing_organisation_numbers_are_not_the_same_supplier() =>
        Assert.False(OrganisationNumber.AreSame(null, ""));

    [Fact]
    public void Order_must_have_the_same_currency() =>
        Assert.Equal(["KVITT-VALUTA"], Codes(Correct, Examples.Order with { Currency = "EUR" }));

    [Fact]
    public void Missing_order_number_is_a_warning() =>
        Assert.Equal(["KVITT-ORDER"], Codes(Correct with { OrderNumber = null }));

    [Fact]
    public void Item_that_was_not_ordered_is_a_warning() =>
        Assert.Equal(["KVITT-VARA"], Codes(WithLine(2, line => line with { ItemNumber = "X-1" })));

    [Fact]
    public void Higher_price_is_a_warning()
    {
        var order = Examples.Order with { Lines = [Examples.Order.Lines[0] with { UnitPrice = 1900m }, .. Examples.Order.Lines.Skip(1)] };

        Assert.Equal(["KVITT-PRIS"], Codes(Correct, order));
    }

    [Fact]
    public void Same_item_on_two_lines_is_added_up()
    {
        var door = Correct.Lines[0];
        var split = Correct with
        {
            Lines = [door with { Quantity = 4, Amount = 8000m }, door with { Quantity = 6, Amount = 12000m }, .. Correct.Lines.Skip(1)],
        };

        Assert.Empty(Codes(split));
    }

    [Fact]
    public void Items_without_number_are_matched_by_name() =>
        Assert.Empty(Codes(WithLine(1, line => line with { ItemNumber = null, Description = "GÅNGJÄRN" })));
}
