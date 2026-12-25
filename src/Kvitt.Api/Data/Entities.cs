using Kvitt.Core;
using Microsoft.AspNetCore.Identity;

namespace Kvitt.Api.Data;

public enum Role
{
    /// <summary>Lägger in fakturor.</summary>
    Registrar,

    /// <summary>Godkänner eller nekar.</summary>
    Approver,

    /// <summary>Allt ovan, och dessutom beställningar och användare.</summary>
    Admin,
}

public enum InvoiceStatus { Pending, Approved, Rejected }

public enum AuditType { Registered, Approved, Rejected }

public class Company
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Name { get; init; }

    /// <summary>Exempelföretag för en besökare. Tas bort efter ett dygn.</summary>
    public bool IsDemo { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
}

public class AppUser : IdentityUser<Guid>
{
    public required Guid CompanyId { get; init; }
    public Company? Company { get; init; }
    public required string Name { get; init; }
    public required Role Role { get; init; }
}

/// <summary>Hör till ett företag och syns aldrig för något annat. Se filtret i <see cref="KvittDb"/>.</summary>
public interface ICompanyOwned
{
    Guid CompanyId { get; }
}

public class Order : ICompanyOwned
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid CompanyId { get; init; }
    public required string Number { get; init; }
    public required string SupplierName { get; init; }
    public required string SupplierOrganisationNumber { get; init; }
    public required string Currency { get; init; }
    public List<OrderRow> Lines { get; init; } = [];

    public PurchaseOrder ToPurchaseOrder() => new(Number, SupplierOrganisationNumber, Currency,
        [.. Lines.OrderBy(l => l.Position).Select(l => new OrderLine(l.ItemNumber, l.Description, l.Quantity, l.UnitPrice))]);
}

public class OrderRow
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required int Position { get; init; }
    public required string ItemNumber { get; init; }
    public required string Description { get; init; }
    public required decimal Quantity { get; init; }
    public required decimal UnitPrice { get; init; }
}

public class InvoiceRecord : ICompanyOwned
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid CompanyId { get; init; }
    public required string Number { get; init; }

    /// <summary>Fakturanumret med stora bokstäver, för att hitta dubbletter.</summary>
    public required string NumberKey { get; init; }
    public required string SupplierName { get; init; }

    /// <summary>Organisationsnumret, eller namnet om nummer saknas. För att hitta dubbletter.</summary>
    public required string SupplierKey { get; init; }
    public required DateOnly IssueDate { get; init; }
    public DateOnly? DueDate { get; init; }
    public required string Currency { get; init; }
    public required decimal Payable { get; init; }

    /// <summary>Filen precis som den laddades upp. Raderna läses härifrån när fakturan visas.</summary>
    public required byte[] SourceFile { get; init; }

    public InvoiceStatus Status { get; private set; } = InvoiceStatus.Pending;
    public required Guid RegisteredById { get; init; }
    public required DateTimeOffset RegisteredAt { get; init; }
    public List<FindingRow> Findings { get; init; } = [];
    public List<AuditEvent> Events { get; init; } = [];
}

public class FindingRow
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required int Position { get; init; }
    public required string Code { get; init; }
    public required Severity Severity { get; init; }
    public required string Message { get; init; }
    public int? Line { get; init; }
}

/// <summary>En händelse i historiken. Läggs bara till, ändras aldrig.</summary>
public class AuditEvent : ICompanyOwned
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid CompanyId { get; init; }
    public Guid InvoiceId { get; init; }
    public required AuditType Type { get; init; }

    /// <summary>Namnet sparas, så att historiken stämmer även om användaren senare byter namn.</summary>
    public required string UserName { get; init; }
    public required Guid UserId { get; init; }
    public string? Comment { get; init; }
    public required DateTimeOffset At { get; init; }
}
