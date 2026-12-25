using Kvitt.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Kvitt.Api.Auth;

/// <summary>
/// Låter en besökare prova utan konto. Varje besökare får ett eget exempelföretag med tre
/// personer, och kan bara byta mellan dem. Riktiga företag går inte att nå den här vägen.
/// </summary>
public static class DemoEndpoints
{
    // Kakan gäller i 12 timmar och rollen går att byta i 12. Efter 24 är ingen inloggad längre.
    public static readonly TimeSpan SwitchWindow = TimeSpan.FromHours(12);
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    public static void MapDemo(this RouteGroupBuilder api)
    {
        api.MapPost("/demo", Start).AllowAnonymous().RequireRateLimiting(Limits.SignIn);
        api.MapPost("/demo/role/{role}", SwitchRole);
    }

    private static async Task<IResult> Start(KvittDb db, SignInManager<AppUser> signIn, TimeProvider time)
    {
        var now = time.GetUtcNow();
        // Städas här i stället för på klockslag, så att databasen får vila när ingen använder sidan.
        await db.Companies.Where(c => c.IsDemo && c.CreatedAt < now - Lifetime).ExecuteDeleteAsync();

        var company = new Company { Name = "Exempelbygg AB", IsDemo = true, CreatedAt = now };
        db.Add(company);
        var registrar = DemoUser(company, "Robin Registrerar", Role.Registrar);
        db.AddRange(registrar, DemoUser(company, "Charlie Chef", Role.Approver), DemoUser(company, "Alex Administratör", Role.Admin));
        db.AddRange(DemoOrders(company));
        await db.SaveChangesAsync();

        await signIn.SignInAsync(registrar, isPersistent: false);
        return Results.NoContent();
    }

    private static async Task<IResult> SwitchRole(Role role, KvittDb db, ICurrentUser me, SignInManager<AppUser> signIn, TimeProvider time)
    {
        var oldest = time.GetUtcNow() - SwitchWindow;
        // Demokonton saknar lösenord. Konton som administratören själv har lagt till går inte att låna.
        var user = await db.Users.FirstOrDefaultAsync(u =>
            u.CompanyId == me.CompanyId && u.Company!.IsDemo && u.Company.CreatedAt > oldest
            && u.Role == role && u.PasswordHash == null);
        if (user is null) return Results.Problem("Det går bara att byta roll i en pågående demo.", statusCode: 403);

        await signIn.SignInAsync(user, isPersistent: false);
        return Results.NoContent();
    }

    private static AppUser DemoUser(Company company, string name, Role role)
    {
        // Inget lösenord: kontot går bara att använda genom demoknapparna.
        var userName = $"demo-{Guid.NewGuid():N}";
        return new AppUser
        {
            CompanyId = company.Id,
            Name = name,
            Role = role,
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            SecurityStamp = Guid.NewGuid().ToString(),
        };
    }

    private static Order[] DemoOrders(Company company) =>
    [
        new()
        {
            CompanyId = company.Id, Number = "B-1001", SupplierName = "Påhittade Dörrar AB",
            SupplierOrganisationNumber = "5599990001", Currency = "SEK",
            Lines =
            [
                new() { Position = 1, ItemNumber = "D-100", Description = "Innerdörr vit 9x21", Quantity = 10, UnitPrice = 2000m },
                new() { Position = 2, ItemNumber = "G-20", Description = "Gångjärn", Quantity = 30, UnitPrice = 49.90m },
                new() { Position = 3, ItemNumber = "F-1", Description = "Frakt", Quantity = 1, UnitPrice = 500m },
            ],
        },
        new()
        {
            CompanyId = company.Id, Number = "B-1002", SupplierName = "Låtsas Färg AB",
            SupplierOrganisationNumber = "5599990003", Currency = "SEK",
            Lines = [new() { Position = 1, ItemNumber = "V-10", Description = "Väggfärg vit 10 l", Quantity = 6, UnitPrice = 749m }],
        },
    ];
}
