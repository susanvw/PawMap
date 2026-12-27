using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;

/// <summary>Per-IP rate limits for the public endpoints (spec 0006).</summary>
public static class RateLimiting
{
    public static IServiceCollection AddPawMapRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var limits = configuration.GetSection("RateLimits").Get<RateLimitOptions>() ?? new RateLimitOptions();

        // Render terminates TLS in front of the app and passes the client IP in X-Forwarded-For.
        // Its proxy addresses aren't fixed, so trust the last hop only (ForwardLimit = 1).
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = configuration.GetValue("ForwardedHeaders:ForwardLimit", 1);
            // On Render this is CF-Connecting-IP, which Cloudflare sets itself, so clients can't forge it (spec 0015).
            if (configuration["ForwardedHeaders:ClientIpHeader"] is { Length: > 0 } header)
            {
                options.ForwardedForHeaderName = header;
            }
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // One chained global limiter: each part only applies to the requests it matches.
            options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                Window(IsCreateReport, "reports-10m", limits.ReportsPer10Minutes, TimeSpan.FromMinutes(10)),
                Window(IsCreateReport, "reports-day", limits.ReportsPerDay, TimeSpan.FromDays(1)),
                Window(IsCreateFlag, "flags-hour", limits.FlagsPerHour, TimeSpan.FromHours(1)),
                Window(IsOwnerAction, "owner-hour", limits.OwnerActionsPerHour, TimeSpan.FromHours(1)),
                Window(IsAdmin, "admin-1m", limits.AdminPerMinute, TimeSpan.FromMinutes(1)),
                Window(IsRead, "reads-1m", limits.ReadsPerMinute, TimeSpan.FromMinutes(1)));

            options.OnRejected = async (context, cancellationToken) =>
            {
                var http = context.HttpContext;
                var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait)
                    ? (int)Math.Ceiling(wait.TotalSeconds)
                    : 60;
                http.Response.Headers.RetryAfter = retryAfter.ToString();

                http.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger("PawMap.RateLimiting")
                    .LogWarning("Rate limited {Ip} on {Method} {Path}",
                        ClientIp(http), http.Request.Method, http.Request.Path);

                await Results.Problem(
                    title: "Too many requests",
                    detail: $"Please wait {retryAfter} seconds and try again.",
                    statusCode: StatusCodes.Status429TooManyRequests)
                    .ExecuteAsync(http);
            };
        });

        return services;
    }

    private static string ClientIp(HttpContext http) => http.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static bool IsCreateReport(HttpRequest r) =>
        HttpMethods.IsPost(r.Method) && r.Path.Value!.TrimEnd('/').Equals("/found-pets", StringComparison.OrdinalIgnoreCase);

    private static bool IsCreateFlag(HttpRequest r) =>
        HttpMethods.IsPost(r.Method)
        && r.Path.StartsWithSegments("/found-pets", StringComparison.OrdinalIgnoreCase)
        && r.Path.Value!.TrimEnd('/').EndsWith("/flags", StringComparison.OrdinalIgnoreCase);

    // PATCH or DELETE of your own report (spec 0013), and hiding or showing posters (spec 0017).
    private static bool IsOwnerAction(HttpRequest r) =>
        ((HttpMethods.IsPatch(r.Method) || HttpMethods.IsDelete(r.Method))
            && (r.Path.StartsWithSegments("/found-pets", StringComparison.OrdinalIgnoreCase)
                || r.Path.StartsWithSegments("/hidden-posters", StringComparison.OrdinalIgnoreCase)))
        || (HttpMethods.IsPost(r.Method)
            && r.Path.StartsWithSegments("/found-pets", StringComparison.OrdinalIgnoreCase)
            && r.Path.Value!.TrimEnd('/').EndsWith("/hide-poster", StringComparison.OrdinalIgnoreCase));

    // Slows down guessing the admin key (spec 0015).
    private static bool IsAdmin(HttpRequest r) => r.Path.StartsWithSegments("/admin", StringComparison.OrdinalIgnoreCase);

    private static bool IsRead(HttpRequest r) =>
        HttpMethods.IsGet(r.Method)
        && (r.Path.StartsWithSegments("/found-pets", StringComparison.OrdinalIgnoreCase)
            || r.Path.StartsWithSegments("/my-reports", StringComparison.OrdinalIgnoreCase)
            // Unlike /health, this one asks the database.
            || r.Path.StartsWithSegments("/health/ready", StringComparison.OrdinalIgnoreCase));

    private static PartitionedRateLimiter<HttpContext> Window(
        Func<HttpRequest, bool> applies, string name, int permits, TimeSpan window) =>
        PartitionedRateLimiter.Create<HttpContext, string>(http =>
            applies(http.Request)
                ? RateLimitPartition.GetFixedWindowLimiter($"{name}:{ClientNetwork.Key(http.Connection.RemoteIpAddress)}", _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permits,
                    Window = window,
                    QueueLimit = 0,
                })
                : RateLimitPartition.GetNoLimiter(name));
}
