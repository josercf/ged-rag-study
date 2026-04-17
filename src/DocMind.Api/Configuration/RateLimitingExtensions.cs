using System.Threading.RateLimiting;
using DocMind.Api.Tenancy;
using Microsoft.AspNetCore.RateLimiting;

namespace DocMind.Api.Configuration;

internal static class RateLimitingExtensions
{
    /// <summary>
    /// Rate limiters particionados por tenant:
    ///   "upload" — 10 req/min (RL-01)
    ///   "search" — 30 req/min (RL-02)
    /// </summary>
    public static IServiceCollection AddDocMindRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy("upload", ctx => BuildPartition(ctx, permitLimit: 10));
            options.AddPolicy("search", ctx => BuildPartition(ctx, permitLimit: 30));
        });

        return services;
    }

    private static RateLimitPartition<string> BuildPartition(HttpContext context, int permitLimit)
    {
        var tenant =
            context.User?.FindFirst(HttpContextCurrentTenant.ClaimName)?.Value ?? "anonymous";
        return RateLimitPartition.GetFixedWindowLimiter(
            tenant,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true,
            }
        );
    }
}
