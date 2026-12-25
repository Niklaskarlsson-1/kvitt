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
            http.Connection.RemoteIpAddress?.ToString() ?? "okänd",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = http.RequestServices.GetRequiredService<IConfiguration>().GetValue("SignInsPerMinute", 10),
                Window = TimeSpan.FromMinutes(1),
            }));
    });
}
