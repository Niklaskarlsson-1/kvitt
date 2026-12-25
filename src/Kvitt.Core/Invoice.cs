namespace Kvitt.Core;

/// <summary>En inläst faktura. Beloppen är de som står i filen, inte uträknade av oss.</summary>
public record Invoice
{
    public required string Number { get; init; }
    public required DateOnly IssueDate { get; init; }
    public DateOnly? DueDate { get; init; }
    public required string Currency { get; init; }
    public required Party Supplier { get; init; }
    public required Party Buyer { get; init; }

    /// <summary>Beställningens nummer. Saknas om leverantören inte har angett det.</summary>
    public string? OrderNumber { get; init; }

    public required IReadOnlyList<InvoiceLine> Lines { get; init; }

    /// <summary>Moms per momssats.</summary>
    public required IReadOnlyList<VatSubtotal> VatSubtotals { get; init; }

    /// <summary>Rabatter och avgifter på hela fakturan.</summary>
    public decimal Allowances { get; init; }
    public decimal Charges { get; init; }

    public required InvoiceTotals Totals { get; init; }
}

public record Party(string Name, string? OrganisationNumber);

/// <param name="ItemNumber">Leverantörens artikelnummer.</param>
/// <param name="BaseQuantity">Antalet som priset gäller för, till exempel 100 om priset är per hundra.</param>
/// <param name="Adjustment">Radens avgifter minus dess rabatter.</param>
public record InvoiceLine(
    string? ItemNumber,
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal Amount,
    decimal BaseQuantity = 1,
    decimal Adjustment = 0);

public record VatSubtotal(decimal TaxableAmount, decimal VatAmount, decimal Rate);

public record InvoiceTotals(
    decimal Lines,
    decimal WithoutVat,
    decimal Vat,
    decimal WithVat,
    decimal Payable,
    decimal Prepaid = 0,
    decimal Rounding = 0);
