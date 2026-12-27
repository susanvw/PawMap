using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;

try
{
    Run(args);
    return 0;
}
// HostAbortedException is how the EF Core tools stop the app on purpose.
catch (Exception error) when (error is not HostAbortedException)
{
    // An unhandled exception aborts the process, but in a container that can hang instead of ending,
    // so a failed deploy never fails. Exit normally with an error code (spec 0016).
    Console.Error.WriteLine($"PawMap could not start or stopped unexpectedly: {error}");
    return 1;
}

static void Run(string[] args)
{
    var builder = WebApplication.CreateBuilder(args);

    // Render tells the service which port to listen on through PORT.
    if (Environment.GetEnvironmentVariable("PORT") is { Length: > 0 } port)
    {
        builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
    }

    builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(
        Database.GetConnectionString(builder.Configuration),
        // Neon can drop a connection while it wakes up (spec 0016).
        npgsql => npgsql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(3), errorCodesToAdd: null)));

    // Photos go to Cloudinary when CLOUDINARY_URL is set (production), otherwise to local disk.
    builder.Services.AddSingleton<IPhotoStorage>(
        builder.Configuration["CLOUDINARY_URL"] is { Length: > 0 } cloudinaryUrl
            ? new CloudinaryPhotoStorage(cloudinaryUrl)
            : new LocalPhotoStorage());

    builder.Services.AddOptions<ModerationOptions>().BindConfiguration("Moderation")
        .Validate(o => o.AutoHideFlagCount > 0, "Moderation:AutoHideFlagCount must be at least 1.")
        .Validate(o => o.HasValidWebhook, "Moderation:AlertWebhookUrl must be an https address, or empty.")
        .ValidateOnStart();
    builder.Services.AddOptions<ListOptions>().BindConfiguration("FoundPetsList")
        .Validate(o => o is { MaxResults: > 0, DefaultDays: > 0, LostDefaultDays: > 0, MyReportsPageSize: > 0 },
            "FoundPetsList values must be at least 1.").ValidateOnStart();
    builder.Services.AddOptions<RetentionOptions>().BindConfiguration("Retention")
        .Validate(o => o.DaysAfterListing >= 0, "Retention:DaysAfterListing must not be negative.").ValidateOnStart();
    builder.Services.AddPawMapRateLimiting(builder.Configuration);

    builder.Services.ConfigureHttpJsonOptions(options =>
        options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

    builder.Services.AddSingleton<NetworkHasher>();
    builder.Services.AddHostedService<RetentionService>();

    // The default HTTP client logging would write the secret webhook address to the log.
    builder.Services.AddHttpClient(ModerationAlerts.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(10))
        .RemoveAllLoggers();
    builder.Services.AddSingleton<ModerationAlerts>();
    builder.Services.AddHostedService(services => services.GetRequiredService<ModerationAlerts>());

    // Unhandled errors return a problem+json body with a trace id and no internal details (spec 0015).
    builder.Services.AddProblemDetails();

    StartupChecks.Validate(builder.Configuration, builder.Environment);

    var app = builder.Build();

    using (var scope = app.Services.CreateScope())
    {
        scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
    }

    app.UseForwardedHeaders();
    app.UseExceptionHandler();
    app.UseRateLimiter();
    app.UseStaticFiles();

    // Render's health check. It leaves the database out: restarting the API doesn't wake a sleeping
    // or broken database (spec 0016). Uptime monitoring should use /health/ready.
    app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));
    app.MapGet("/health/ready", async (AppDbContext db, CancellationToken cancellationToken) =>
        await db.Database.CanConnectAsync(cancellationToken)
            ? Results.Ok(new { status = "ready" })
            : Results.Problem(title: "Database unavailable", statusCode: StatusCodes.Status503ServiceUnavailable));

    app.MapFoundPetEndpoints();
    app.MapAdminEndpoints(app.Configuration);

    app.Run();
}

// Lets the test project start the API with WebApplicationFactory.
public partial class Program;
