using System.Threading.RateLimiting;

namespace Kvitt.Api;

public static class Limits
{
    public const string SignIn = "sign-in";

    /// <summary>Begränsar inloggning och nya demoföretag per adress och minut.</summary>
    public static IServiceCollection AddLimits(this IServiceCollection services) => services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddPolicy(SignIn, http => RateLimitPartition.GetFixedWindowLimiter(
            ClientAddress(http),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = http.RequestServices.GetRequiredService<IConfiguration>().GetValue("SignInsPerMinute", 10),
                Window = TimeSpan.FromMinutes(1),
            }));
    });

    /// <summary>
    /// I drift går all trafik genom Render, så anslutningens adress är Renders. Besökarens står i ett sidhuvud.
    /// Det läses bara om ClientIpHeader är satt, för annars kan vem som helst skicka en påhittad adress.
    /// </summary>
    private static string ClientAddress(HttpContext http)
    {
        var header = http.RequestServices.GetRequiredService<IConfiguration>()["ClientIpHeader"];
        var address = header is { Length: > 0 } ? http.Request.Headers[header].ToString() : "";
        return address.Length > 0 ? address : http.Connection.RemoteIpAddress?.ToString() ?? "okänd";
    }
}
