using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Nstech.Shared.Core.Security;
using Nstech.Modules.Identity;
using Nstech.Shared.Api;

namespace Nstech.Host;

internal static partial class RateLimits
{
    internal static void AddHostRateLimiter(this IServiceCollection services, IConfiguration configuration)
    {
        var global = Positive(configuration, "GlobalPermitLimit", 300);
        var login = Positive(configuration, "AuthPermitLimit", 5);
        var write = Positive(configuration, "WritePermitLimit", 30);
        var readTokens = Positive(configuration, "ReadTokensPerPeriod", 20);
        var readBurst = Positive(configuration, "ReadBurst", 20);
        var window = TimeSpan.FromSeconds(Positive(configuration, "WindowSeconds", 60));
        var readPeriod = TimeSpan.FromSeconds(Positive(configuration, "ReadPeriodSeconds", 10));

        // Routing and authentication run first so named policies can use the authenticated subject.
        // https://learn.microsoft.com/aspnet/core/performance/rate-limit
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(
                context => Fixed(Ip(context), global, window));
            options.AddPolicy(IdentityModule.LoginRateLimit, context => Fixed(Ip(context), login, window));
            options.AddPolicy(ApiRateLimits.Write, context => RateLimitPartition.GetSlidingWindowLimiter(
                Subject(context), _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = write,
                    Window = window,
                    SegmentsPerWindow = 6,
                    QueueLimit = 0,
                    AutoReplenishment = true
                }));
            options.AddPolicy(ApiRateLimits.Read, context => RateLimitPartition.GetTokenBucketLimiter(
                Subject(context), _ => new TokenBucketRateLimiterOptions
                {
                    TokenLimit = readBurst,
                    TokensPerPeriod = readTokens,
                    ReplenishmentPeriod = readPeriod,
                    QueueLimit = 0,
                    AutoReplenishment = true
                }));
            options.OnRejected = async (context, _) =>
            {
                var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var delay) ? delay : window;
                context.HttpContext.Response.Headers.RetryAfter =
                    Math.Max(1, Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                var logger = context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Nstech.Host.RateLimits");
                var policy = context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;
                Rejected(logger, policy ?? "global");
                await HttpErrors.WriteAsync(context.HttpContext, StatusCodes.Status429TooManyRequests);
            };
        });
    }

    private static RateLimitPartition<string> Fixed(string key, int limit, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limit,
            Window = window,
            AutoReplenishment = true,
            QueueLimit = 0
        });

    private static string Ip(HttpContext context) => context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    private static string Subject(HttpContext context) => context.User.FindFirstValue(AuthClaimTypes.Subject) is { } subject
        ? $"user:{subject}" : $"ip:{Ip(context)}";

    private static int Positive(IConfiguration configuration, string name, int defaultValue)
    {
        var value = configuration.GetValue($"RateLimiting:{name}", defaultValue);
        return value > 0 ? value : throw new InvalidOperationException($"RateLimiting:{name} must be positive.");
    }

    [LoggerMessage(EventId = 303, Level = LogLevel.Warning, Message = "Rate limit atingido no endpoint com política {Policy}")]
    private static partial void Rejected(ILogger logger, string policy);
}
