using System.ComponentModel.DataAnnotations;
using Kvitt.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Kvitt.Api.Auth;

public record LoginRequest([Required] string Email, [Required] string Password);

public record NewUser(
    [Required, EmailAddress, StringLength(200)] string Email,
    [Required, StringLength(100)] string Name,
    [Required, StringLength(200)] string Password,
    [EnumDataType(typeof(Role))] Role Role);

public record UserView(Guid Id, string Name, Role Role, string? Email);

public record MeView(Guid Id, string Name, Role Role, string Company, bool IsDemo);

public static class AuthEndpoints
{
    public static void MapAuth(this RouteGroupBuilder api)
    {
        api.MapPost("/auth/login", Login).AllowAnonymous().RequireRateLimiting(Limits.SignIn);
        api.MapPost("/auth/logout", Logout);
        api.MapGet("/auth/me", Me);
        api.MapGet("/users", ListUsers).RequireAuthorization(Policies.Administer);
        api.MapPost("/users", CreateUser).RequireAuthorization(Policies.Administer);
    }

    private static async Task<IResult> Login(LoginRequest request, SignInManager<AppUser> signIn)
    {
        var result = await signIn.PasswordSignInAsync(request.Email, request.Password, isPersistent: false, lockoutOnFailure: true);
        // Samma svar i alla lägen, så att man inte kan ta reda på vilka adresser som finns.
        return result.Succeeded
            ? Results.NoContent()
            : Results.Problem("Fel e-post eller lösenord, eller för många försök.", statusCode: 401);
    }

    private static async Task<IResult> Logout(SignInManager<AppUser> signIn)
    {
        await signIn.SignOutAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> Me(KvittDb db, ICurrentUser me)
    {
        var view = await db.Users.Where(u => u.Id == me.Id)
            .Select(u => new MeView(u.Id, u.Name, u.Role, u.Company!.Name, u.Company.IsDemo))
            .SingleOrDefaultAsync();
        return view is null ? Results.Unauthorized() : Results.Ok(view);
    }

    // Användare har inget automatiskt filter, eftersom inloggningen måste kunna leta bland alla.
    private static async Task<List<UserView>> ListUsers(KvittDb db, ICurrentUser me) =>
        await db.Users.Where(u => u.CompanyId == me.CompanyId)
            .OrderBy(u => u.Name)
            .Select(u => new UserView(u.Id, u.Name, u.Role, u.Email))
            .ToListAsync();

    private static async Task<IResult> CreateUser(NewUser request, UserManager<AppUser> users, ICurrentUser me)
    {
        var email = request.Email.Trim();
        var user = new AppUser
        {
            UserName = email,
            Email = email,
            Name = request.Name.Trim(),
            Role = request.Role,
            CompanyId = me.CompanyId,
        };
        var result = await users.CreateAsync(user, request.Password);
        if (result.Succeeded)
            return Results.Created($"/api/users/{user.Id}", new UserView(user.Id, user.Name, user.Role, user.Email));

        return Results.Problem(
            result.Errors.Any(e => e.Code.StartsWith("Password"))
                ? "Lösenordet måste ha minst 10 tecken, varav minst 4 olika."
                : "Det går inte att skapa en användare med den e-postadressen.",
            statusCode: 400);
    }
}
