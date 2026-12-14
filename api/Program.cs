using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Render tells the service which port to listen on through PORT.
if (Environment.GetEnvironmentVariable("PORT") is { Length: > 0 } port)
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(Database.GetConnectionString(builder.Configuration)));

// Photos go to Cloudinary when CLOUDINARY_URL is set (production), otherwise to local disk.
builder.Services.AddSingleton<IPhotoStorage>(
    builder.Configuration["CLOUDINARY_URL"] is { Length: > 0 } cloudinaryUrl
        ? new CloudinaryPhotoStorage(cloudinaryUrl)
        : new LocalPhotoStorage());

builder.Services.Configure<ModerationOptions>(builder.Configuration.GetSection("Moderation"));
builder.Services.Configure<ListOptions>(builder.Configuration.GetSection("FoundPetsList"));
builder.Services.AddPawMapRateLimiting(builder.Configuration);

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}

app.UseForwardedHeaders();
app.UseRateLimiter();
app.UseStaticFiles();

app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));

app.MapFoundPetEndpoints();
app.MapAdminEndpoints(app.Configuration);

app.Run();

// Lets the test project start the API with WebApplicationFactory.
public partial class Program;
