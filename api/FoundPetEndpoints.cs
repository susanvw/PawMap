using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

public static class FoundPetEndpoints
{
    /// <summary>Server-side cap on the whole upload request: the 10 MB photo plus form fields (spec 0006).</summary>
    public const long MaxUploadRequestBytes = FoundPetValidation.MaxPhotoBytes + 1024 * 1024;

    public static void MapFoundPetEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/found-pets", CreateAsync)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxUploadRequestBytes))
            .WithMetadata(new RequestFormLimitsAttribute { MultipartBodyLengthLimit = MaxUploadRequestBytes });

        app.MapGet("/found-pets", ListAsync);

        app.MapGet("/found-pets/{id:int}", async (int id, AppDbContext db) =>
            await db.FoundPets.FirstOrDefaultAsync(p => p.Id == id && !p.Hidden) is { } foundPet
                ? Results.Ok(FoundPetResponse.From(foundPet))
                : Results.NotFound());

        app.MapPost("/found-pets/{id:int}/flags", FlagAsync);
    }

    private static async Task<IResult> CreateAsync(
        [FromForm] CreateFoundPetRequest request, AppDbContext db, IPhotoStorage photoStorage)
    {
        var errors = FoundPetValidation.Validate(request, out var species, out var extension);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var photo = await photoStorage.SaveAsync(request.Photo, extension);

        var foundPet = new FoundPet
        {
            Species = species,
            PhotoUrl = photo.Url,
            PhotoPublicId = photo.PublicId,
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            Status = "Found",
            CreatedAt = DateTimeOffset.UtcNow
        };

        db.FoundPets.Add(foundPet);
        await db.SaveChangesAsync();

        return Results.Created($"/found-pets/{foundPet.Id}", FoundPetResponse.From(foundPet));
    }

    /// <summary>
    /// GET /found-pets[?minLat=&amp;minLng=&amp;maxLat=&amp;maxLng=][&amp;since=] (spec 0009).
    /// Newest first, capped at ListOptions.MaxResults. X-Truncated: true when more matched.
    /// </summary>
    private static async Task<IResult> ListAsync(
        [AsParameters] ListFoundPetsQuery query, AppDbContext db, IOptions<ListOptions> listOptions, HttpResponse response)
    {
        var errors = query.Validate();
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var options = listOptions.Value;
        var since = query.Since ?? DateTimeOffset.UtcNow.AddDays(-options.DefaultDays);

        var pets = db.FoundPets.Where(p => !p.Hidden && p.CreatedAt >= since);
        if (query.HasBox)
        {
            pets = pets.Where(p =>
                p.Latitude >= query.MinLat && p.Latitude <= query.MaxLat &&
                p.Longitude >= query.MinLng && p.Longitude <= query.MaxLng);
        }

        var results = await pets
            .OrderByDescending(p => p.CreatedAt)
            .Take(options.MaxResults + 1)
            .ToListAsync();

        var truncated = results.Count > options.MaxResults;
        response.Headers["X-Truncated"] = truncated ? "true" : "false";

        return Results.Ok(results.Take(options.MaxResults).Select(FoundPetResponse.From));
    }

    private static async Task<IResult> FlagAsync(
        int id, CreateFlagRequest request, AppDbContext db, IOptions<ModerationOptions> moderation)
    {
        var errors = new Dictionary<string, string[]>();
        if (!Enum.TryParse<FlagReason>(request.Reason, ignoreCase: true, out var reason) || !Enum.IsDefined(reason))
        {
            errors["reason"] = [$"Reason must be one of: {string.Join(", ", Enum.GetNames<FlagReason>())}"];
        }
        if (string.IsNullOrWhiteSpace(request.DeviceId) || request.DeviceId.Length > 100)
        {
            errors["deviceId"] = ["DeviceId is required and must be 100 characters or fewer."];
        }
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var foundPet = await db.FoundPets.FirstOrDefaultAsync(p => p.Id == id && !p.Hidden);
        if (foundPet is null)
        {
            return Results.NotFound();
        }

        // One flag per device per report; repeats are accepted but change nothing.
        var alreadyFlagged = await db.ReportFlags.AnyAsync(f => f.FoundPetId == id && f.DeviceId == request.DeviceId);
        if (alreadyFlagged)
        {
            return Results.NoContent();
        }

        db.ReportFlags.Add(new ReportFlag
        {
            FoundPetId = id,
            Reason = reason,
            DeviceId = request.DeviceId!,
            CreatedAt = DateTimeOffset.UtcNow,
        });

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // A simultaneous flag from the same device hit the unique index; treat it as a repeat.
            return Results.NoContent();
        }

        // Auto-hide once enough flags arrive since the last admin review.
        var reviewedAt = foundPet.ReviewedAt ?? DateTimeOffset.MinValue;
        var flagsSinceReview = await db.ReportFlags.CountAsync(f => f.FoundPetId == id && f.CreatedAt > reviewedAt);
        if (flagsSinceReview >= moderation.Value.AutoHideFlagCount)
        {
            foundPet.Hidden = true;
            await db.SaveChangesAsync();
        }

        return Results.NoContent();
    }
}

public record CreateFlagRequest(string? Reason, string? DeviceId);

public class ListFoundPetsQuery
{
    public double? MinLat { get; set; }
    public double? MinLng { get; set; }
    public double? MaxLat { get; set; }
    public double? MaxLng { get; set; }
    public DateTimeOffset? Since { get; set; }

    public bool HasBox => MinLat is not null;

    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        double?[] box = [MinLat, MinLng, MaxLat, MaxLng];

        if (box.Any(v => v is null) && box.Any(v => v is not null))
        {
            errors["box"] = ["Give all of minLat, minLng, maxLat and maxLng, or none of them."];
            return errors;
        }
        if (!HasBox) return errors;

        if (MinLat is < -90 or > 90 || MaxLat is < -90 or > 90)
        {
            errors["latitude"] = ["minLat and maxLat must be between -90 and 90."];
        }
        if (MinLng is < -180 or > 180 || MaxLng is < -180 or > 180)
        {
            errors["longitude"] = ["minLng and maxLng must be between -180 and 180."];
        }
        if (MinLat > MaxLat || MinLng > MaxLng)
        {
            errors["box"] = ["minLat must not be greater than maxLat, and minLng not greater than maxLng."];
        }
        return errors;
    }
}

public class CreateFoundPetRequest
{
    public required string Species { get; set; }
    public string? Comment { get; set; }
    public required double Latitude { get; set; }
    public required double Longitude { get; set; }
    public required IFormFile Photo { get; set; }
}

public static class FoundPetValidation
{
    public const long MaxPhotoBytes = 10 * 1024 * 1024;
    public const int MaxCommentLength = 500;

    // The stored file extension comes from this list, never from the uploaded file name.
    private static readonly Dictionary<string, string> AllowedPhotoTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp",
        ["image/heic"] = ".heic",
    };

    public static Dictionary<string, string[]> Validate(
        CreateFoundPetRequest request, out PetSpecies species, out string extension)
    {
        var errors = new Dictionary<string, string[]>();
        extension = "";

        if (!Enum.TryParse(request.Species, ignoreCase: true, out species) || !Enum.IsDefined(species))
        {
            errors["species"] = [$"Species must be one of: {string.Join(", ", Enum.GetNames<PetSpecies>())}"];
        }

        if (request.Latitude is < -90 or > 90 || double.IsNaN(request.Latitude))
        {
            errors["latitude"] = ["Latitude must be between -90 and 90."];
        }

        if (request.Longitude is < -180 or > 180 || double.IsNaN(request.Longitude))
        {
            errors["longitude"] = ["Longitude must be between -180 and 180."];
        }

        if (request.Comment is { Length: > MaxCommentLength })
        {
            errors["comment"] = [$"Comment must be {MaxCommentLength} characters or fewer."];
        }

        if (request.Photo.Length == 0)
        {
            errors["photo"] = ["Photo is empty."];
        }
        else if (request.Photo.Length > MaxPhotoBytes)
        {
            errors["photo"] = ["Photo must be 10 MB or smaller."];
        }
        else if (!AllowedPhotoTypes.TryGetValue(request.Photo.ContentType ?? "", out extension!))
        {
            extension = "";
            errors["photo"] = ["Photo must be a JPEG, PNG, WebP or HEIC image."];
        }

        return errors;
    }
}
