using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// Moderation endpoints (spec 0007). Every request needs the X-Admin-Key header to match
/// the ADMIN_API_KEY setting. Without ADMIN_API_KEY the endpoints answer 404.
/// </summary>
public static class AdminEndpoints
{
    public const string KeyHeader = "X-Admin-Key";

    public static void MapAdminEndpoints(this IEndpointRouteBuilder app, IConfiguration configuration)
    {
        var adminKey = configuration["ADMIN_API_KEY"];
        var admin = app.MapGroup("/admin").AddEndpointFilter(async (context, next) =>
        {
            if (string.IsNullOrEmpty(adminKey))
            {
                return Results.NotFound();
            }
            var given = context.HttpContext.Request.Headers[KeyHeader].ToString();
            if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(adminKey)))
            {
                return Results.Unauthorized();
            }
            return await next(context);
        });

        admin.MapGet("/found-pets", async (bool? flagged, AppDbContext db, CancellationToken cancellationToken) =>
        {
            var pets = db.FoundPets.AsNoTracking().Include(p => p.Flags).AsQueryable();
            if (flagged == true)
            {
                pets = pets.Where(p => p.Flags.Any());
            }
            var results = await pets.OrderByDescending(p => p.CreatedAt).Take(500).ToListAsync(cancellationToken);
            return Results.Ok(results.Select(AdminFoundPetResponse.From));
        });

        admin.MapMethods("/found-pets/{id:int}", ["PATCH"], async (
            int id, AdminUpdateRequest request, AppDbContext db, CancellationToken cancellationToken) =>
        {
            var foundPet = await db.FoundPets.Include(p => p.Flags).FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
            if (foundPet is null) return Results.NotFound();

            if (request.Hidden is { } hidden)
            {
                foundPet.Hidden = hidden;
                // Reviewing resets the auto-hide count: only flags after now count again.
                foundPet.ReviewedAt = DateTimeOffset.UtcNow;
            }
            await db.SaveChangesAsync(cancellationToken);
            return Results.Ok(AdminFoundPetResponse.From(foundPet));
        });

        admin.MapDelete("/found-pets/{id:int}", async (
            int id, AppDbContext db, IPhotoStorage photoStorage, CancellationToken cancellationToken) =>
        {
            var foundPet = await db.FoundPets.FindAsync([id], cancellationToken);
            if (foundPet is null) return Results.NotFound();

            await ReportRemoval.DeleteAsync(db, photoStorage, foundPet, cancellationToken);
            return Results.NoContent();
        });
    }
}

public record AdminUpdateRequest(bool? Hidden);

public record AdminFlagResponse(FlagReason Reason, DateTimeOffset CreatedAt);

public record AdminFoundPetResponse(
    int Id,
    ReportKind Kind,
    PetSpecies Species,
    string? PetName,
    string PhotoUrl,
    string? Comment,
    double Latitude,
    double Longitude,
    string Status,
    DateTimeOffset CreatedAt,
    string? ContactPhone,
    string? ContactEmail,
    bool Hidden,
    DateTimeOffset? ReviewedAt,
    IEnumerable<AdminFlagResponse> Flags)
{
    public static AdminFoundPetResponse From(FoundPet p) => new(
        p.Id, p.Kind, p.Species, p.PetName, p.PhotoUrl, p.Comment, p.Latitude, p.Longitude, p.Status, p.CreatedAt,
        p.ContactPhone, p.ContactEmail, p.Hidden, p.ReviewedAt,
        p.Flags.OrderBy(f => f.CreatedAt).Select(f => new AdminFlagResponse(f.Reason, f.CreatedAt)));
}
