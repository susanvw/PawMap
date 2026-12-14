using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

public static class FoundPetEndpoints
{
    /// <summary>Server-side cap on the whole upload request: the 10 MB photo plus form fields (spec 0006).</summary>
    public const long MaxUploadRequestBytes = FoundPetValidation.MaxPhotoBytes + 1024 * 1024;

    /// <summary>The app's random per-install id (spec 0013). Only its hash is stored.</summary>
    public const string DeviceIdHeader = "X-Device-Id";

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

        // Owner actions (spec 0013).
        app.MapGet("/my-reports", MyReportsAsync);
        app.MapMethods("/found-pets/{id:int}", ["PATCH"], UpdateOwnAsync);
        app.MapDelete("/found-pets/{id:int}", DeleteOwnAsync);
    }

    /// <summary>SHA-256 hex of a device id, or null when there is no usable id.</summary>
    public static string? HashDeviceId(string? deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId) || deviceId.Length > 100) return null;
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(deviceId.Trim())));
    }

    private static string? DeviceHash(HttpRequest request) => HashDeviceId(request.Headers[DeviceIdHeader].ToString());

    private static Task<FoundPet?> FindOwnAsync(AppDbContext db, int id, string? hash) =>
        hash is null
            ? Task.FromResult<FoundPet?>(null)
            : db.FoundPets.FirstOrDefaultAsync(p => p.Id == id && !p.Hidden && p.OwnerDeviceHash == hash);

    private static async Task<IResult> MyReportsAsync(HttpRequest request, AppDbContext db)
    {
        var hash = DeviceHash(request);
        if (hash is null)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["deviceId"] = [$"The {DeviceIdHeader} header is required."],
            });
        }

        var reports = await db.FoundPets
            .Where(p => p.OwnerDeviceHash == hash && !p.Hidden)
            .OrderByDescending(p => p.CreatedAt)
            .Take(100)
            .ToListAsync();

        // The poster sees their own contact details even after reuniting.
        return Results.Ok(reports.Select(p => FoundPetResponse.From(p) with
        {
            ContactPhone = p.ContactPhone,
            ContactEmail = p.ContactEmail,
        }));
    }

    private static async Task<IResult> UpdateOwnAsync(int id, OwnerUpdateRequest body, HttpRequest request, AppDbContext db)
    {
        if (body.Status != ReportStatus.Reunited)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["status"] = [$"Status can only be set to {ReportStatus.Reunited}."],
            });
        }

        var foundPet = await FindOwnAsync(db, id, DeviceHash(request));
        if (foundPet is null) return Results.NotFound();

        foundPet.Status = ReportStatus.Reunited;
        await db.SaveChangesAsync();
        return Results.Ok(FoundPetResponse.From(foundPet));
    }

    private static async Task<IResult> DeleteOwnAsync(int id, HttpRequest request, AppDbContext db, IPhotoStorage photoStorage)
    {
        var foundPet = await FindOwnAsync(db, id, DeviceHash(request));
        if (foundPet is null) return Results.NotFound();

        await photoStorage.DeleteAsync(foundPet.PhotoUrl, foundPet.PhotoPublicId);
        db.FoundPets.Remove(foundPet);
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> CreateAsync(
        [FromForm] CreateFoundPetRequest request, HttpRequest httpRequest, AppDbContext db, IPhotoStorage photoStorage)
    {
        var errors = FoundPetValidation.Validate(request, out var species, out var kind, out var extension);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var photo = await photoStorage.SaveAsync(request.Photo, extension);

        var foundPet = new FoundPet
        {
            Kind = kind,
            Species = species,
            PetName = Clean(request.PetName),
            PhotoUrl = photo.Url,
            PhotoPublicId = photo.PublicId,
            Comment = Clean(request.Comment),
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            Status = ReportStatus.Open,
            CreatedAt = DateTimeOffset.UtcNow,
            OwnerDeviceHash = DeviceHash(httpRequest),
            ContactPhone = Clean(request.ContactPhone),
            ContactEmail = Clean(request.ContactEmail),
        };

        db.FoundPets.Add(foundPet);
        await db.SaveChangesAsync();

        return Results.Created($"/found-pets/{foundPet.Id}", FoundPetResponse.From(foundPet));
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// GET /found-pets[?minLat=&amp;minLng=&amp;maxLat=&amp;maxLng=][&amp;since=][&amp;kind=][&amp;species=] (specs 0009, 0012).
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
        var now = DateTimeOffset.UtcNow;
        var foundSince = query.Since ?? now.AddDays(-options.DefaultDays);
        var lostSince = query.Since ?? now.AddDays(-options.LostDefaultDays);

        var pets = db.FoundPets.Where(p =>
            !p.Hidden && p.Status != ReportStatus.Reunited &&
            (p.Kind == ReportKind.Lost ? p.CreatedAt >= lostSince : p.CreatedAt >= foundSince));
        if (query.ParsedKind is { } kind)
        {
            pets = pets.Where(p => p.Kind == kind);
        }
        if (query.ParsedSpecies is { } species)
        {
            pets = pets.Where(p => p.Species == species);
        }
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

public record OwnerUpdateRequest(string? Status);

public class ListFoundPetsQuery
{
    public double? MinLat { get; set; }
    public double? MinLng { get; set; }
    public double? MaxLat { get; set; }
    public double? MaxLng { get; set; }
    public DateTimeOffset? Since { get; set; }
    public string? Kind { get; set; }
    public string? Species { get; set; }

    public bool HasBox => MinLat is not null;
    public ReportKind? ParsedKind { get; private set; }
    public PetSpecies? ParsedSpecies { get; private set; }

    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();

        if (!string.IsNullOrEmpty(Kind))
        {
            if (Enum.TryParse<ReportKind>(Kind, ignoreCase: true, out var kind) && Enum.IsDefined(kind)) ParsedKind = kind;
            else errors["kind"] = [$"Kind must be one of: {string.Join(", ", Enum.GetNames<ReportKind>())}"];
        }
        if (!string.IsNullOrEmpty(Species))
        {
            if (Enum.TryParse<PetSpecies>(Species, ignoreCase: true, out var species) && Enum.IsDefined(species)) ParsedSpecies = species;
            else errors["species"] = [$"Species must be one of: {string.Join(", ", Enum.GetNames<PetSpecies>())}"];
        }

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
    /// <summary>Found (default, for older app builds) or Lost (spec 0012).</summary>
    public string? Kind { get; set; }
    public required string Species { get; set; }
    public string? PetName { get; set; }
    public string? ContactPhone { get; set; }
    public string? ContactEmail { get; set; }
    public string? Comment { get; set; }
    public required double Latitude { get; set; }
    public required double Longitude { get; set; }
    public required IFormFile Photo { get; set; }
}

public static class FoundPetValidation
{
    public const long MaxPhotoBytes = 10 * 1024 * 1024;
    public const int MaxCommentLength = 500;
    public const int MaxPetNameLength = 50;
    public const int MaxEmailLength = 254;

    private static readonly Regex EmailPattern = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);
    private static readonly Regex PhoneCharacters = new(@"^[0-9 +\-()]+$", RegexOptions.Compiled);

    // The stored file extension comes from this list, never from the uploaded file name.
    private static readonly Dictionary<string, string> AllowedPhotoTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp",
        ["image/heic"] = ".heic",
    };

    public static Dictionary<string, string[]> Validate(
        CreateFoundPetRequest request, out PetSpecies species, out ReportKind kind, out string extension)
    {
        var errors = new Dictionary<string, string[]>();
        extension = "";

        kind = ReportKind.Found;
        if (!string.IsNullOrWhiteSpace(request.Kind) &&
            (!Enum.TryParse(request.Kind, ignoreCase: true, out kind) || !Enum.IsDefined(kind)))
        {
            errors["kind"] = [$"Kind must be one of: {string.Join(", ", Enum.GetNames<ReportKind>())}"];
        }

        if (request.PetName is { } petName && petName.Trim().Length > MaxPetNameLength)
        {
            errors["petName"] = [$"Pet name must be {MaxPetNameLength} characters or fewer."];
        }

        if (!string.IsNullOrWhiteSpace(request.ContactEmail))
        {
            var email = request.ContactEmail.Trim();
            if (email.Length > MaxEmailLength || !EmailPattern.IsMatch(email))
            {
                errors["contactEmail"] = ["Contact email doesn't look like an email address."];
            }
        }

        if (!string.IsNullOrWhiteSpace(request.ContactPhone))
        {
            var phone = request.ContactPhone.Trim();
            var digits = phone.Count(char.IsAsciiDigit);
            if (!PhoneCharacters.IsMatch(phone) || digits < 7 || digits > 20)
            {
                errors["contactPhone"] = ["Contact phone must have 7 to 20 digits, and only digits, spaces, +, -, ( and )."];
            }
        }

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
