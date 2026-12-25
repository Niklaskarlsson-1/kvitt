using System.Net;

namespace Kvitt.Api.Tests;

public class InvoiceFlowTests(KvittApp app) : IClassFixture<KvittApp>
{
    [Fact]
    public async Task An_invoice_is_registered_approved_and_remembered()
    {
        var visitor = await app.StartDemo();
        var url = await visitor.UploadExample("korrekt");

        await visitor.Become("Approver");
        var before = await visitor.Get(url);
        Assert.Equal("Pending", before.Text("status"));
        Assert.True(before.GetProperty("canDecide").GetBoolean());
        Assert.Equal(0, before.GetProperty("findings").GetArrayLength());
        Assert.Equal(3, before.GetProperty("invoice").GetProperty("lines").GetArrayLength());

        await visitor.Post($"{url}/approve");

        var after = await visitor.Get(url);
        Assert.Equal("Approved", after.Text("status"));
        Assert.False(after.GetProperty("canDecide").GetBoolean());
        Assert.Equal(
            ["Registered Robin Registrerar", "Approved Charlie Chef"],
            after.GetProperty("history").EnumerateArray().Select(h => $"{h.Text("type")} {h.Text("user")}"));
    }

    [Fact]
    public async Task Wrong_quantity_can_be_rejected_with_a_reason()
    {
        var visitor = await app.StartDemo();
        var url = await visitor.UploadExample("fel-antal");
        await visitor.Become("Approver");

        var finding = (await visitor.Get(url)).GetProperty("findings")[0];
        Assert.Equal("Fakturan gäller 12 Innerdörr vit 9x21, men beställningen gäller 10.", finding.Text("message"));

        await visitor.Post($"{url}/reject", new { comment = "Vi fick bara tio dörrar." });
        Assert.Equal("Vi fick bara tio dörrar.", (await visitor.Get(url)).GetProperty("history")[1].Text("comment"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Rejecting_requires_a_reason(string comment)
    {
        var visitor = await app.StartDemo();
        var url = await visitor.UploadExample("korrekt");
        await visitor.Become("Approver");

        await visitor.Post($"{url}/reject", new { comment }, HttpStatusCode.BadRequest);
        Assert.Equal("Pending", (await visitor.Get(url)).Text("status"));
    }

    [Fact]
    public async Task An_invoice_with_wrong_sums_cannot_be_approved()
    {
        var visitor = await app.StartDemo();
        var url = await visitor.UploadExample("fel-summa");
        await visitor.Become("Approver");

        Assert.False((await visitor.Get(url)).GetProperty("canBeApproved").GetBoolean());
        await visitor.Post($"{url}/approve", expected: HttpStatusCode.Conflict);
        await visitor.Post($"{url}/reject", new { comment = "Fel summa." });
    }

    [Fact]
    public async Task The_same_invoice_is_only_registered_once_even_at_the_same_time()
    {
        var visitor = await app.StartDemo();
        var codes = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            try { await visitor.UploadExample("korrekt"); return 201; }
            catch (Exception e) when (e.Message.Contains("gav 409")) { return 409; }
        }));

        Assert.Equal(1, codes.Count(c => c == 201));
        Assert.Equal(1, (await visitor.Get("/api/invoices")).GetArrayLength());
    }

    [Fact]
    public async Task A_corrected_invoice_can_reuse_the_number_of_a_rejected_one()
    {
        var visitor = await app.StartDemo();
        var url = await visitor.UploadExample("korrekt");
        // Samma nummer med andra versaler och samma leverantör är fortfarande en dubblett.
        await visitor.Upload(Visitor.Example("korrekt").Replace("5599990001<", "559999-0001<"), HttpStatusCode.Conflict);

        await visitor.Become("Approver");
        await visitor.Post($"{url}/reject", new { comment = "Fel" });
        await visitor.Become("Registrar");
        await visitor.UploadExample("korrekt");
    }

    [Fact]
    public async Task Only_the_first_of_two_decisions_counts()
    {
        var visitor = await app.StartDemo();
        var url = await visitor.UploadExample("korrekt");
        await visitor.Become("Approver");

        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(async i =>
        {
            try
            {
                await (i % 2 == 0 ? visitor.Post($"{url}/approve") : visitor.Post($"{url}/reject", new { comment = "Nej" }));
                return 1;
            }
            catch (Exception e) when (e.Message.Contains("gav 409")) { return 0; }
        }));

        Assert.Equal(1, results.Sum());
        Assert.Equal(2, (await visitor.Get(url)).GetProperty("history").GetArrayLength());
    }

    [Fact]
    public async Task Bad_files_get_a_clear_answer()
    {
        var visitor = await app.StartDemo();

        Assert.StartsWith("Filen går inte att läsa", (await visitor.Upload("hej", HttpStatusCode.UnprocessableEntity)).Text("detail"));
        await visitor.Upload(new string('x', 1_000_001), HttpStatusCode.RequestEntityTooLarge);
        await visitor.Upload(Visitor.Example("korrekt").Replace("2027-101", new string('9', 101)), HttpStatusCode.UnprocessableEntity);
        Assert.Equal(0, (await visitor.Get("/api/invoices")).GetArrayLength());
    }

    [Fact]
    public async Task The_original_file_can_be_downloaded()
    {
        var client = app.CreateClient();
        var visitor = new Visitor(client);
        await visitor.Post("/api/demo");
        var url = await visitor.UploadExample("korrekt");

        var response = await client.GetAsync($"{url}/file");

        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal(Visitor.Example("korrekt"), await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_new_order_is_used_for_the_next_invoice()
    {
        var visitor = await app.StartDemo();
        await visitor.Become("Admin");
        object Order(string organisationNumber) => new
        {
            number = "B-9999",
            supplierName = "Påhittade Dörrar AB",
            supplierOrganisationNumber = organisationNumber,
            currency = "SEK",
            lines = new[]
            {
                new { itemNumber = "D-100", description = "Innerdörr", quantity = 10m, unitPrice = 2000m },
                new { itemNumber = "G-20", description = "Gångjärn", quantity = 30m, unitPrice = 49.90m },
                new { itemNumber = "F-1", description = "Frakt", quantity = 1m, unitPrice = 500m },
            },
        };
        await visitor.Post("/api/orders", Order("123"), HttpStatusCode.BadRequest);
        await visitor.Post("/api/orders", Order("559999-0001"), HttpStatusCode.Created);
        await visitor.Post("/api/orders", Order("559999-0001"), HttpStatusCode.Conflict);

        var url = await visitor.UploadExample("okand-bestallning");
        Assert.Equal(0, (await visitor.Get(url)).GetProperty("findings").GetArrayLength());
    }
}
