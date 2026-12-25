using Kvitt.Api.Auth;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Kvitt.Api.Data;

public class KvittDb(DbContextOptions<KvittDb> options, ICurrentUser user) : IdentityUserContext<AppUser, Guid>(options), IDataProtectionKeyContext
{
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<InvoiceRecord> Invoices => Set<InvoiceRecord>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    // Läses varje gång en fråga körs, så filtren nedan följer den som är inloggad.
    private Guid CompanyId => user.CompanyId;

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);

        model.Entity<AppUser>(e =>
        {
            e.Property(u => u.Role).HasConversion<string>();
            e.HasOne(u => u.Company).WithMany().HasForeignKey(u => u.CompanyId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<Order>(e =>
        {
            e.HasIndex(o => new { o.CompanyId, o.Number }).IsUnique();
            e.HasMany(o => o.Lines).WithOne().IsRequired().OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<InvoiceRecord>(e =>
        {
            e.Property(i => i.Status).HasConversion<string>();
            // Stoppar dubbletter även när två personer laddar upp samtidigt.
            // Nekade räknas inte, så att leverantören kan skicka en rättad faktura med samma nummer.
            e.HasIndex(i => new { i.CompanyId, i.SupplierKey, i.NumberKey })
                .IsUnique()
                .HasFilter($"\"Status\" <> '{nameof(InvoiceStatus.Rejected)}'");
            e.HasIndex(i => new { i.CompanyId, i.RegisteredAt });
            e.HasMany(i => i.Findings).WithOne().IsRequired().OnDelete(DeleteBehavior.Cascade);
            e.HasMany(i => i.Events).WithOne().HasForeignKey(a => a.InvoiceId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<FindingRow>().Property(f => f.Severity).HasConversion<string>();
        model.Entity<AuditEvent>().Property(a => a.Type).HasConversion<string>();

        CompanyOwned<Order>(model);
        CompanyOwned<InvoiceRecord>(model);
        CompanyOwned<AuditEvent>(model);
    }

    /// <summary>Varje fråga begränsas till det egna företaget, även om någon glömmer att skriva det.</summary>
    private void CompanyOwned<T>(ModelBuilder model) where T : class, ICompanyOwned
    {
        model.Entity<T>().HasQueryFilter(x => x.CompanyId == CompanyId);
        model.Entity<T>().HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Cascade);
    }
}

public static class DbErrors
{
    public static bool IsDuplicate(this DbUpdateException e) =>
        e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
