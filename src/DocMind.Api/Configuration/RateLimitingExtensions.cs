using System.Threading.RateLimiting;
using DocMind.Api.Tenancy;
using Microsoft.AspNetCore.RateLimiting;

namespace DocMind.Api.Configuration;

internal static class RateLimitingExtensions
{
    /// <summary>
    /// Rate limiter com política "upload" particionada por tenant (RL-01):
    /// 10 uploads por minuto por tenant. Excedentes recebem 429.
    /// </summary>
    public static IServiceCollection AddDocMindRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy(
                "upload",
                context =>
                {
                    var tenant =
                        context.User?.FindFirst(HttpContextCurrentTenant.ClaimName)?.Value
                        ?? "anonymous";
                    return RateLimitPartition.GetFixedWindowLimiter(
                        tenant,
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = 10,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0,
                            AutoReplenishment = true,
                        }
                    );
                }
            );
        });

        return services;
    }
}
