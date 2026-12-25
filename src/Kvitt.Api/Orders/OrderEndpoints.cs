using System.ComponentModel.DataAnnotations;
using Kvitt.Api.Auth;
using Kvitt.Api.Data;
using Kvitt.Core;
using Microsoft.EntityFrameworkCore;

namespace Kvitt.Api.Orders;

public record OrderLineDto(
    [Required, StringLength(100)] string ItemNumber,
    [Required, StringLength(200)] string Description,
    [Range(0.001, 1_000_000)] decimal Quantity,
    [Range(0, 1_000_000_000)] decimal UnitPrice);

public record NewOrder(
    [Required, StringLength(100)] string Number,
    [Required, StringLength(200)] string SupplierName,
    [Required, RegularExpression(@"\d{6}-?\d{4}", ErrorMessage = "Organisationsnumret ska ha tio siffror.")] string SupplierOrganisationNumber,
    [Required, RegularExpression("[A-Z]{3}", ErrorMessage = "Valutan ska ha tre stora bokstäver, till exempel SEK.")] string Currency,
    [Required, Length(1, 200, ErrorMessage = "Beställningen måste ha mellan 1 och 200 rader.")] List<OrderLineDto> Lines);

public record OrderView(Guid Id, string Number, string SupplierName, string SupplierOrganisationNumber, string Currency, List<OrderLineDto> Lines);

public static class OrderEndpoints
{
    public static void MapOrders(this RouteGroupBuilder api)
    {
        api.MapGet("/orders", List);
        api.MapPost("/orders", Create).RequireAuthorization(Policies.Administer);
    }

    private static async Task<List<OrderView>> List(KvittDb db) =>
        await db.Orders.OrderBy(o => o.Number).Take(200).Select(o => new OrderView(
            o.Id, o.Number, o.SupplierName, o.SupplierOrganisationNumber, o.Currency,
            o.Lines.OrderBy(l => l.Position).Select(l => new OrderLineDto(l.ItemNumber, l.Description, l.Quantity, l.UnitPrice)).ToList()))
            .ToListAsync();

    private static async Task<IResult> Create(NewOrder request, KvittDb db, ICurrentUser me)
    {
        var order = new Order
        {
            CompanyId = me.CompanyId,
            Number = request.Number.Trim(),
            SupplierName = request.SupplierName.Trim(),
            SupplierOrganisationNumber = OrganisationNumber.Normalize(request.SupplierOrganisationNumber),
            Currency = request.Currency,
            Lines = [.. request.Lines.Select((l, i) => new OrderRow
            {
                Position = i,
                ItemNumber = l.ItemNumber.Trim(),
                Description = l.Description.Trim(),
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
            })],
        };
        db.Add(order);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.IsDuplicate())
        {
            return Results.Problem($"Beställning {order.Number} finns redan.", statusCode: 409);
        }
        return Results.Created($"/api/orders/{order.Id}", new { order.Id });
    }
}
