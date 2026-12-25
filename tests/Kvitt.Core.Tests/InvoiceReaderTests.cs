using System.Text;

namespace Kvitt.Core.Tests;

public class InvoiceReaderTests
{
    private static Invoice Parse(string xml) => InvoiceReader.Read(new MemoryStream(Encoding.UTF8.GetBytes(xml)));

    /// <summary>Läser den korrekta fakturan med en sak utbytt, och ger felmeddelandet.</summary>
    private static string ErrorAfter(string oldText, string newText)
    {
        var xml = Examples.Text("korrekt");
        Assert.Contains(oldText, xml);
        return Assert.Throws<InvoiceFormatException>(() => Parse(xml.Replace(oldText, newText))).Message;
    }

    [Fact]
    public void Reads_the_invoice()
    {
        var invoice = Examples.Read("korrekt");

        Assert.Equal("2027-101", invoice.Number);
        Assert.Equal(new DateOnly(2027, 1, 15), invoice.IssueDate);
        Assert.Equal(new DateOnly(2027, 2, 14), invoice.DueDate);
        Assert.Equal("SEK", invoice.Currency);
        Assert.Equal(new Party("Påhittade Dörrar AB", "5599990001"), invoice.Supplier);
        Assert.Equal("B-1001", invoice.OrderNumber);
        Assert.Equal(new InvoiceLine("G-20", "Gångjärn", 30, 49.90m, 1497.00m), invoice.Lines[1]);
        Assert.Equal([new VatSubtotal(21997.00m, 5499.25m, 25)], invoice.VatSubtotals);
        Assert.Equal(new InvoiceTotals(21997.00m, 21997.00m, 5499.25m, 27496.25m, 27496.00m, 0, -0.25m), invoice.Totals);
    }

    [Fact]
    public void Order_number_NA_means_that_it_is_missing() =>
        Assert.Null(Parse(Examples.Text("korrekt").Replace("B-1001", "NA")).OrderNumber);

    [Theory]
    [InlineData("")]
    [InlineData("Det här är ingen faktura")]
    [InlineData("<Invoice>")]
    public void Rejects_a_file_that_is_not_xml(string content) =>
        Assert.StartsWith("Filen går inte att läsa", Assert.Throws<InvoiceFormatException>(() => Parse(content)).Message);

    [Fact]
    public void Rejects_other_xml() =>
        Assert.Contains("inte en e-faktura", Assert.Throws<InvoiceFormatException>(() => Parse("<bok/>")).Message);

    [Fact]
    public void Says_what_is_missing()
    {
        Assert.Equal("Filen saknar fakturanummer.", ErrorAfter("<cbc:ID>2027-101</cbc:ID>", ""));
        Assert.Equal("Filen saknar leverantörens namn.", ErrorAfter("<cbc:RegistrationName>Påhittade Dörrar AB</cbc:RegistrationName>", ""));
    }

    [Theory]
    [InlineData("2 000,00")]
    [InlineData("1e9")]
    [InlineData("99999999999999999999")]
    public void Rejects_a_strange_amount(string amount) =>
        Assert.Contains("inte ett giltigt belopp", ErrorAfter(">2000.00<", $">{amount}<"));

    [Fact]
    public void Rejects_a_date_that_does_not_exist() =>
        Assert.Contains("inte ett giltigt datum", ErrorAfter("2027-01-15", "2027-02-30"));

    [Fact]
    public void Rejects_a_price_per_zero_items() =>
        Assert.Contains("större än noll", ErrorAfter("49.90</cbc:PriceAmount>", "49.90</cbc:PriceAmount><cbc:BaseQuantity>0</cbc:BaseQuantity>"));

    [Fact]
    public void Never_reads_files_from_the_server()
    {
        var secret = Path.GetTempFileName();
        try
        {
            File.WriteAllText(secret, "hemligt");
            var attack = Examples.Text("korrekt")
                .Replace("<Invoice ", $"<!DOCTYPE Invoice [<!ENTITY x SYSTEM \"{new Uri(secret)}\">]><Invoice ")
                .Replace("2027-101", "&x;");

            var error = Assert.Throws<InvoiceFormatException>(() => Parse(attack));
            Assert.DoesNotContain("hemligt", error.ToString());
        }
        finally
        {
            File.Delete(secret);
        }
    }

    [Fact]
    public void Rejects_a_file_that_is_too_large() =>
        Assert.Contains("för stor", ErrorAfter("Allt stämmer.", new string('x', InvoiceReader.MaxCharacters)));
}
