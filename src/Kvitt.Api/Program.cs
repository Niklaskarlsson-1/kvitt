using System.Text.Json.Serialization;
using Kvitt.Api;
using Kvitt.Api.Auth;
using Kvitt.Api.Data;
using Kvitt.Api.Invoices;
using Kvitt.Api.Orders;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

services.AddDbContext<KvittDb>((provider, options) =>
    options.UseNpgsql(provider.GetRequiredService<IConfiguration>().GetDatabase()));
services.AddSingleton(TimeProvider.System);
services.AddHttpContextAccessor();
services.AddScoped<ICurrentUser, CurrentUser>();

// Nycklarna som skyddar kakan sparas i databasen. Då är man fortfarande inloggad när servern har startat om.
services.AddDataProtection().SetApplicationName("Kvitt").PersistKeysToDbContext<KvittDb>();

services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
services.AddIdentityCore<AppUser>(options =>
    {
        // Längd skyddar bättre än krav på specialtecken.
        options.Password = new() { RequiredLength = 10, RequiredUniqueChars = 4, RequireDigit = false, RequireLowercase = false, RequireUppercase = false, RequireNonAlphanumeric = false };
        options.Lockout.MaxFailedAccessAttempts = 5;
    })
    .AddEntityFrameworkStores<KvittDb>()
    .AddSignInManager()
    .AddClaimsPrincipalFactory<ClaimsFactory>();
services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "kvitt";
    options.Cookie.HttpOnly = true;
    // Kakan skickas aldrig från andra webbplatser. Det stoppar förfalskade anrop (CSRF).
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(12);
    options.SlidingExpiration = false;
});

services.AddAuthorizationBuilder()
    .AddPolicy(Policies.Register, p => p.RequireRole(nameof(Role.Registrar), nameof(Role.Admin)))
    .AddPolicy(Policies.Decide, p => p.RequireRole(nameof(Role.Approver), nameof(Role.Admin)))
    .AddPolicy(Policies.Administer, p => p.RequireRole(nameof(Role.Admin)));

services.AddLimits();
services.AddValidation();
services.AddProblemDetails();
services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
// Samma svar på felaktiga anrop i utveckling som i drift: 400, inte ett serverfel.
services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSecurityHeaders();
app.UseWebPage();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// Allt under /api kräver inloggning om inget annat anges. Då är en glömd rad säker i stället för öppen.
var api = app.MapGroup("/api").RequireAuthorization().DisableCookieRedirect();
api.MapGet("/health", () => Results.Ok()).AllowAnonymous();
api.MapAuth();
api.MapDemo();
api.MapInvoices();
api.MapOrders();
api.MapFallback(() => Results.NotFound());
app.MapWebPage();

await using (var scope = app.Services.CreateAsyncScope())
    await scope.ServiceProvider.GetRequiredService<KvittDb>().Database.MigrateAsync();

app.Run();

/// <summary>Synlig för testerna, som startar hela API:et.</summary>
public partial class Program;
