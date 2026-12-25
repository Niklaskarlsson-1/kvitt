namespace Kvitt.Core;

/// <summary>Det som företaget har beställt, och som fakturan jämförs med.</summary>
public record PurchaseOrder(
    string Number,
    string SupplierOrganisationNumber,
    string Currency,
    IReadOnlyList<OrderLine> Lines);

public record OrderLine(string ItemNumber, string Description, decimal Quantity, decimal UnitPrice);
