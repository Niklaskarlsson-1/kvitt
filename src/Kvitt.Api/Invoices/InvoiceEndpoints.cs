using System.ComponentModel.DataAnnotations;
using Kvitt.Api.Auth;
using Kvitt.Api.Data;
using Kvitt.Core;
using Microsoft.EntityFrameworkCore;

namespace Kvitt.Api.Invoices;

public record InvoiceSummary(
    Guid Id, string Number, string Supplier, DateOnly IssueDate, DateOnly? DueDate, decimal Payable, string Currency,
    InvoiceStatus Status, DateTimeOffset RegisteredAt, int Errors, int Warnings);

/// <param name="CanDecide">Om den som frågar får godkänna eller neka just den här fakturan.</param>
public record InvoiceDetail(
    Guid Id, InvoiceStatus Status, Invoice Invoice, IReadOnlyList<Finding> Findings, IReadOnlyList<HistoryItem> History,
    bool CanDecide, bool CanBeApproved);

public record HistoryItem(AuditType Type, string User, string? Comment, DateTimeOffset At);

public record RejectRequest([Required(ErrorMessage = "Skriv varför fakturan nekas."), StringLength(1000)] string Comment);

public static class InvoiceEndpoints
{
    private const int MaxBytes = 1_000_000;
    private const int PageSize = 200;
    private const int MaxDemoInvoices = 20;

    public static void MapInvoices(this RouteGroupBuilder api)
    {
        api.MapGet("/invoices", List);
        api.MapGet("/invoices/{id:guid}", Get);
        api.MapGet("/invoices/{id:guid}/file", GetFile);
        api.MapPost("/invoices", Register).RequireAuthorization(Policies.Register);
        api.MapPost("/invoices/{id:guid}/approve", Approve).RequireAuthorization(Policies.Decide);
        api.MapPost("/invoices/{id:guid}/reject", Reject).RequireAuthorization(Policies.Decide);
    }

    private static async Task<List<InvoiceSummary>> List(KvittDb db, InvoiceStatus? status) =>
        await db.Invoices
            .Where(i => status == null || i.Status == status)
            .OrderByDescending(i => i.RegisteredAt)
            .Take(PageSize)
            .Select(i => new InvoiceSummary(
                i.Id, i.Number, i.SupplierName, i.IssueDate, i.DueDate, i.Payable, i.Currency, i.Status, i.RegisteredAt,
                i.Findings.Count(f => f.Severity == Severity.Error),
                i.Findings.Count(f => f.Severity == Severity.Warning)))
            .ToListAsync();

    private static async Task<IResult> Get(Guid id, KvittDb db, ICurrentUser me, HttpContext http)
    {
        var record = await db.Invoices.AsNoTracking().AsSplitQuery()
            .Include(i => i.Findings).Include(i => i.Events)
            .SingleOrDefaultAsync(i => i.Id == id);
        if (record is null) return NotFound();

        Finding[] findings = [.. record.Findings.OrderBy(f => f.Position).Select(f => new Finding(f.Code, f.Severity, f.Message, f.Line))];
        var mayDecide = http.User.IsInRole(nameof(Role.Approver)) || http.User.IsInRole(nameof(Role.Admin));
        return Results.Ok(new InvoiceDetail(
            record.Id,
            record.Status,
            InvoiceReader.Read(new MemoryStream(record.SourceFile)),
            findings,
            [.. record.Events.OrderBy(e => e.At).Select(e => new HistoryItem(e.Type, e.UserName, e.Comment, e.At))],
            CanDecide: mayDecide && record.Status == InvoiceStatus.Pending && record.RegisteredById != me.Id,
            CanBeApproved: InvoiceChecks.CanBeApproved(findings)));
    }

    private static async Task<IResult> GetFile(Guid id, KvittDb db)
    {
        var file = await db.Invoices.Where(i => i.Id == id).Select(i => i.SourceFile).SingleOrDefaultAsync();
        // Laddas alltid ner. En uppladdad fil ska aldrig öppnas som en sida hos oss.
        return file is null ? NotFound() : Results.File(file, "application/xml", $"faktura-{id}.xml");
    }

    private static async Task<IResult> Register(HttpRequest request, KvittDb db, ICurrentUser me, TimeProvider time)
    {
        if (await ReadBody(request) is not { } file)
            return Results.Problem("Filen är för stor. Högst 1 MB.", statusCode: 413);

        Invoice invoice;
        try
        {
            invoice = InvoiceReader.Read(new MemoryStream(file));
        }
        catch (InvoiceFormatException e)
        {
            return Results.Problem(e.Message, statusCode: 422);
        }

        // Demon är öppen för alla. Gränsen gör att ingen kan fylla databasen.
        if (await db.Companies.AnyAsync(c => c.Id == me.CompanyId && c.IsDemo) && await db.Invoices.CountAsync() >= MaxDemoInvoices)
            return Results.Problem($"Demon rymmer {MaxDemoInvoices} fakturor. Starta en ny demo för att fortsätta.", statusCode: 409);

        var order = invoice.OrderNumber is null
            ? null
            : await db.Orders.AsNoTracking().Include(o => o.Lines).SingleOrDefaultAsync(o => o.Number == invoice.OrderNumber);
        var findings = InvoiceChecks.Run(invoice, order?.ToPurchaseOrder());
        var now = time.GetUtcNow();

        var record = new InvoiceRecord
        {
            CompanyId = me.CompanyId,
            Number = invoice.Number,
            NumberKey = invoice.Number.ToUpperInvariant(),
            SupplierName = invoice.Supplier.Name,
            SupplierKey = OrganisationNumber.Normalize(invoice.Supplier.OrganisationNumber) is { Length: > 0 } number
                ? number
                : invoice.Supplier.Name.ToUpperInvariant(),
            IssueDate = invoice.IssueDate,
            DueDate = invoice.DueDate,
            Currency = invoice.Currency,
            Payable = invoice.Totals.Payable,
            SourceFile = file,
            RegisteredById = me.Id,
            RegisteredAt = now,
            Findings = [.. findings.Select((f, i) => new FindingRow { Position = i, Code = f.Code, Severity = f.Severity, Message = f.Message, Line = f.Line })],
            Events = [Event(me, AuditType.Registered, null, now)],
        };
        db.Add(record);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.IsDuplicate())
        {
            return Results.Problem($"Faktura {invoice.Number} från {invoice.Supplier.Name} finns redan.", statusCode: 409);
        }
        return Results.Created($"/api/invoices/{record.Id}", new { record.Id });
    }

    private static Task<IResult> Approve(Guid id, KvittDb db, ICurrentUser me, TimeProvider time) =>
        Decide(id, InvoiceStatus.Approved, null, db, me, time);

    private static Task<IResult> Reject(Guid id, RejectRequest request, KvittDb db, ICurrentUser me, TimeProvider time) =>
        Decide(id, InvoiceStatus.Rejected, request.Comment.Trim(), db, me, time);

    private static async Task<IResult> Decide(Guid id, InvoiceStatus decision, string? comment, KvittDb db, ICurrentUser me, TimeProvider time)
    {
        var invoice = await db.Invoices.Where(i => i.Id == id)
            .Select(i => new { i.RegisteredById, HasErrors = i.Findings.Any(f => f.Severity == Severity.Error) })
            .SingleOrDefaultAsync();
        if (invoice is null) return NotFound();
        if (invoice.RegisteredById == me.Id)
            return Results.Problem("Du kan inte godkänna eller neka en faktura som du själv har registrerat.", statusCode: 403);
        if (decision == InvoiceStatus.Approved && invoice.HasErrors)
            return Results.Problem("Fakturan har fel som måste rättas av leverantören. Den går bara att neka.", statusCode: 409);

        // Beslutet och historiken sparas tillsammans, eller inte alls.
        await using var transaction = await db.Database.BeginTransactionAsync();
        // Villkoret på status gör att bara det första beslutet gäller om två personer klickar samtidigt.
        var changed = await db.Invoices.Where(i => i.Id == id && i.Status == InvoiceStatus.Pending)
            .ExecuteUpdateAsync(set => set.SetProperty(i => i.Status, decision));
        if (changed == 0) return Results.Problem("Fakturan är redan avgjord.", statusCode: 409);

        var type = decision == InvoiceStatus.Approved ? AuditType.Approved : AuditType.Rejected;
        db.Add(Event(me, type, comment, time.GetUtcNow(), id));
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Results.NoContent();
    }

    private static AuditEvent Event(ICurrentUser me, AuditType type, string? comment, DateTimeOffset at, Guid invoiceId = default) => new()
    {
        CompanyId = me.CompanyId,
        InvoiceId = invoiceId,
        Type = type,
        UserId = me.Id,
        UserName = me.Name,
        Comment = comment,
        At = at,
    };

    /// <summary>Läser högst 1 MB. Storleken som avsändaren uppger går inte att lita på.</summary>
    private static async Task<byte[]?> ReadBody(HttpRequest request)
    {
        using var memory = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int read;
        while ((read = await request.Body.ReadAsync(buffer, request.HttpContext.RequestAborted)) > 0)
        {
            if (memory.Length + read > MaxBytes) return null;
            memory.Write(buffer, 0, read);
        }
        return memory.ToArray();
    }

    private static IResult NotFound() => Results.Problem("Fakturan finns inte.", statusCode: 404);
}
