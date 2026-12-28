using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

public static class RateLimits
{
    public const string Login = "login";
    public const string Upload = "upload";

    public static void AddHyperCoreRateLimits(this IServiceCollection services) => services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        // Slows password guessing: counted per network address.
        options.AddPolicy(Login, context => PerMinute(context.Connection.RemoteIpAddress?.ToString(), 10));
        // Stops one account from flooding the queue.
        options.AddPolicy(Upload, context => PerMinute(context.User.Identity?.Name, 20));
    });

    private static RateLimitPartition<string> PerMinute(string? key, int permits) =>
        RateLimitPartition.GetFixedWindowLimiter(key ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = TimeSpan.FromMinutes(1) });
}
