using System.Security.Claims;
using Kvitt.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Kvitt.Api.Auth;

/// <summary>Den som gör anropet. Allt kommer från den signerade kakan, aldrig från själva anropet.</summary>
public interface ICurrentUser
{
    Guid Id { get; }
    Guid CompanyId { get; }
    string Name { get; }
}

public class CurrentUser(IHttpContextAccessor http) : ICurrentUser
{
    public const string CompanyClaim = "company";
    public const string DisplayNameClaim = "display_name";

    // Utan inloggning blir id:t tomt, och då matchar filtren i databasen ingenting.
    public Guid Id => Read(ClaimTypes.NameIdentifier);
    public Guid CompanyId => Read(CompanyClaim);
    public string Name => http.HttpContext?.User.FindFirstValue(DisplayNameClaim) ?? "";

    private Guid Read(string claim) =>
        Guid.TryParse(http.HttpContext?.User.FindFirstValue(claim), out var id) ? id : Guid.Empty;
}

/// <summary>Lägger företag, namn och roll i kakan vid inloggning.</summary>
public class ClaimsFactory(UserManager<AppUser> users, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<AppUser>(users, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(AppUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new(CurrentUser.CompanyClaim, user.CompanyId.ToString()));
        identity.AddClaim(new(CurrentUser.DisplayNameClaim, user.Name));
        identity.AddClaim(new(ClaimTypes.Role, user.Role.ToString()));
        return identity;
    }
}

public static class Policies
{
    public const string Register = "register";
    public const string Decide = "decide";
    public const string Administer = "administer";
}
