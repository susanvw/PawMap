using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

public static class FoundPetEndpoints
{
    /// <summary>Server-side cap on the whole upload request: the 10 MB photo plus form fields (spec 0006).</summary>
    public const long MaxUploadRequestBytes = FoundPetValidation.MaxPhotoBytes + 1024 * 1024;

    /// <summary>The app's random per-install id (spec 0013). Only its hash is stored.</summary>
    public const string DeviceIdHeader = "X-Device-Id";

    /// <summary>Random key per report. Resending with the same key returns the saved report (spec 0015).</summary>
    public const string SubmissionKeyHeader = "Idempotency-Key";
    public const int MaxSubmissionKeyLength = 64;

    public static void MapFoundPetEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/found-pets", CreateAsync)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxUploadRequestBytes))
            .WithMetadata(new RequestFormLimitsAttribute { MultipartBodyLengthLimit = MaxUploadRequestBytes });

        app.MapGet("/found-pets", ListAsync);

        app.MapGet("/found-pets/{id:int}", async (
            int id, AppDbContext db, IOptions<ListOptions> listOptions, CancellationToken cancellationToken) =>
            await db.FoundPets.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id && !p.Hidden, cancellationToken) is { } foundPet
                ? Results.Ok(FoundPetResponse.From(foundPet, listOptions.Value))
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

    // Hidden reports are included: posters can still delete their own data (spec 0015).
    private static Task<FoundPet?> FindOwnAsync(AppDbContext db, int id, string? hash, CancellationToken cancellationToken) =>
        hash is null
            ? Task.FromResult<FoundPet?>(null)
            : db.FoundPets.FirstOrDefaultAsync(p => p.Id == id && p.OwnerDeviceHash == hash, cancellationToken);

    private static async Task<IResult> MyReportsAsync(
        HttpRequest request, AppDbContext db, IOptions<ListOptions> listOptions, CancellationToken cancellationToken)
    {
        var hash = DeviceHash(request);
        if (hash is null)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["deviceId"] = [$"The {DeviceIdHeader} header is required."],
            });
        }

        var reports = await db.FoundPets.AsNoTracking()
            .Where(p => p.OwnerDeviceHash == hash)
            .OrderByDescending(p => p.CreatedAt)
            .Take(100)
            .ToListAsync(cancellationToken);

        // The poster always sees their own contact details, and is told when a report is hidden.
        return Results.Ok(reports.Select(p => FoundPetResponse.From(p, listOptions.Value) with
        {
            ContactPhone = p.ContactPhone,
            ContactEmail = p.ContactEmail,
            Hidden = p.Hidden ? true : null,
        }));
    }

    private static async Task<IResult> UpdateOwnAsync(
        int id, OwnerUpdateRequest body, HttpRequest request, AppDbContext db, IOptions<ListOptions> listOptions,
        CancellationToken cancellationToken)
    {
        if (body.Status != ReportStatus.Reunited)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["status"] = [$"Status can only be set to {ReportStatus.Reunited}."],
            });
        }

        var foundPet = await FindOwnAsync(db, id, DeviceHash(request), cancellationToken);
        if (foundPet is null) return Results.NotFound();

        foundPet.Status = ReportStatus.Reunited;
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(FoundPetResponse.From(foundPet, listOptions.Value));
    }

    private static async Task<IResult> DeleteOwnAsync(
        int id, HttpRequest request, AppDbContext db, IPhotoStorage photoStorage, CancellationToken cancellationToken)
    {
        var foundPet = await FindOwnAsync(db, id, DeviceHash(request), cancellationToken);
        if (foundPet is null) return Results.NotFound();

        await ReportRemoval.DeleteAsync(db, photoStorage, foundPet, cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> CreateAsync(
        [FromForm] CreateFoundPetRequest request, HttpRequest httpRequest, AppDbContext db, IPhotoStorage photoStorage,
        IOptions<ListOptions> listOptions, ILoggerFactory loggerFactory, CancellationToken cancellationToken)
    {
        var errors = FoundPetValidation.Validate(request, out var species, out var kind, out var extension);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var ownerHash = DeviceHash(httpRequest);
        var submissionKey = Clean(httpRequest.Headers[SubmissionKeyHeader].ToString());
        if (submissionKey is { Length: > MaxSubmissionKeyLength })
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["idempotencyKey"] = [$"The {SubmissionKeyHeader} header must be {MaxSubmissionKeyLength} characters or fewer."],
            });
        }
        // Keys only mean something per device, so without a device id there's nothing to match.
        if (ownerHash is null) submissionKey = null;

        IResult Saved(FoundPet p) => Results.Created($"/found-pets/{p.Id}", FoundPetResponse.From(p, listOptions.Value));
        Task<FoundPet?> FindSavedAsync() => db.FoundPets.AsNoTracking()
            .FirstOrDefaultAsync(p => p.OwnerDeviceHash == ownerHash && p.SubmissionKey == submissionKey, cancellationToken);

        // The app resends after a timeout; the first attempt may have been saved after all.
        if (submissionKey is not null && await FindSavedAsync() is { } alreadySaved) return Saved(alreadySaved);

        var photo = await photoStorage.SaveAsync(request.Photo, extension, cancellationToken);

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
            OwnerDeviceHash = ownerHash,
            SubmissionKey = submissionKey,
            ContactPhone = Clean(request.ContactPhone),
            ContactEmail = Clean(request.ContactEmail),
        };

        db.FoundPets.Add(foundPet);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception error)
        {
            // Don't leave a public photo behind for a report that was never saved.
            try
            {
                await photoStorage.DeleteAsync(photo.Url, photo.PublicId);
            }
            catch (Exception cleanupError)
            {
                loggerFactory.CreateLogger("PawMap.Reports").LogError(cleanupError,
                    "Could not delete the photo {PublicId} of a report that failed to save", photo.PublicId);
            }

            // The same submission arrived twice at once and the other one won.
            if (submissionKey is not null && IsUniqueViolation(error) && await FindSavedAsync() is { } winner) return Saved(winner);
            throw;
        }

        return Saved(foundPet);
    }

    private static bool IsUniqueViolation(Exception error) =>
        error is DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } };

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// GET /found-pets[?minLat=&amp;minLng=&amp;maxLat=&amp;maxLng=][&amp;since=][&amp;kind=][&amp;species=] (specs 0009, 0012).
    /// Newest first, capped at ListOptions.MaxResults. X-Truncated: true when more matched.
    /// </summary>
    private static async Task<IResult> ListAsync(
        [AsParameters] ListFoundPetsQuery query, AppDbContext db, IOptions<ListOptions> listOptions, HttpResponse response,
        CancellationToken cancellationToken)
    {
        var errors = query.Validate();
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var options = listOptions.Value;
        var now = DateTimeOffset.UtcNow;
        // Postgres timestamps are compared in UTC; Npgsql refuses any other offset.
        var since = query.Since?.ToUniversalTime();
        var foundSince = since ?? now.AddDays(-options.DefaultDays);
        var lostSince = since ?? now.AddDays(-options.LostDefaultDays);

        var pets = db.FoundPets.AsNoTracking().Where(p =>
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
            pets = pets.Where(p => p.Latitude >= query.MinLat && p.Latitude <= query.MaxLat);
            // minLng > maxLng is a box that crosses the 180° meridian, e.g. 170 to -170 (spec 0015).
            pets = query.MinLng <= query.MaxLng
                ? pets.Where(p => p.Longitude >= query.MinLng && p.Longitude <= query.MaxLng)
                : pets.Where(p => p.Longitude >= query.MinLng || p.Longitude <= query.MaxLng);
        }

        var results = await pets
            .OrderByDescending(p => p.CreatedAt)
            .Take(options.MaxResults + 1)
            .ToListAsync(cancellationToken);

        var truncated = results.Count > options.MaxResults;
        response.Headers["X-Truncated"] = truncated ? "true" : "false";

        return Results.Ok(results.Take(options.MaxResults).Select(p => FoundPetResponse.From(p, options)));
    }

    private static async Task<IResult> FlagAsync(
        int id, CreateFlagRequest request, HttpContext http, AppDbContext db, NetworkHasher networkHasher,
        IOptions<ModerationOptions> moderation, ILoggerFactory loggerFactory, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        if (!Enum.TryParse<FlagReason>(request.Reason, ignoreCase: true, out var reason) || !Enum.IsDefined(reason))
        {
            errors["reason"] = [$"Reason must be one of: {string.Join(", ", Enum.GetNames<FlagReason>())}"];
        }
        var deviceHash = HashDeviceId(request.DeviceId);
        if (deviceHash is null)
        {
            errors["deviceId"] = ["DeviceId is required and must be 100 characters or fewer."];
        }
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var foundPet = await db.FoundPets.FirstOrDefaultAsync(p => p.Id == id && !p.Hidden, cancellationToken);
        if (foundPet is null)
        {
            return Results.NotFound();
        }

        // One flag per device per report; repeats are accepted but change nothing.
        var alreadyFlagged = await db.ReportFlags.AnyAsync(
            f => f.FoundPetId == id && f.DeviceHash == deviceHash, cancellationToken);
        if (alreadyFlagged)
        {
            return Results.NoContent();
        }

        db.ReportFlags.Add(new ReportFlag
        {
            FoundPetId = id,
            Reason = reason,
            DeviceHash = deviceHash!,
            NetworkHash = networkHasher.Hash(http.Connection.RemoteIpAddress),
            CreatedAt = DateTimeOffset.UtcNow,
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException error) when (IsUniqueViolation(error))
        {
            // A simultaneous flag from the same device hit the unique index; treat it as a repeat.
            return Results.NoContent();
        }

        // Auto-hide once flags from enough different networks arrive since the last admin review.
        // Device ids are easy to invent, so they alone can't hide someone's report (spec 0015).
        var reviewedAt = foundPet.ReviewedAt ?? DateTimeOffset.MinValue;
        var networksSinceReview = await db.ReportFlags
            .Where(f => f.FoundPetId == id && f.CreatedAt > reviewedAt && f.NetworkHash != null)
            .Select(f => f.NetworkHash)
            .Distinct()
            .CountAsync(cancellationToken);
        if (networksSinceReview >= moderation.Value.AutoHideFlagCount)
        {
            foundPet.Hidden = true;
            await db.SaveChangesAsync(cancellationToken);
            loggerFactory.CreateLogger("PawMap.Moderation").LogWarning(
                "Report {ReportId} was hidden automatically after flags from {Networks} networks; please review it",
                id, networksSinceReview);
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

        if (box.Any(v => !double.IsFinite(v!.Value)))
        {
            errors["box"] = ["minLat, minLng, maxLat and maxLng must be numbers."];
            return errors;
        }

        if (MinLat is < -90 or > 90 || MaxLat is < -90 or > 90)
        {
            errors["latitude"] = ["minLat and maxLat must be between -90 and 90."];
        }
        if (MinLng is < -180 or > 180 || MaxLng is < -180 or > 180)
        {
            errors["longitude"] = ["minLng and maxLng must be between -180 and 180."];
        }
        if (MinLat > MaxLat)
        {
            errors["box"] = ["minLat must not be greater than maxLat."];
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
    public const int MaxPhoneLength = 30;

    private static readonly Regex EmailPattern = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);
    private static readonly Regex PhoneCharacters = new(@"^[0-9 +\-()]+$", RegexOptions.Compiled);

    private static readonly HashSet<string> AllowedPhotoTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/png", "image/webp", "image/heic",
    };

    /// <summary>
    /// The extension for the image format the file really contains, or null when it isn't an allowed
    /// image. The file name and declared content type come from the client and can't be trusted.
    /// </summary>
    public static string? DetectExtension(Stream stream)
    {
        Span<byte> head = stackalloc byte[12];
        var read = stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
        if (read < head.Length) return null;

        if (head.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])) return ".jpg";
        if (head.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) return ".png";
        if (head.StartsWith("RIFF"u8) && head[8..].SequenceEqual("WEBP"u8)) return ".webp";
        if (head[4..8].SequenceEqual("ftyp"u8))
        {
            var brand = Encoding.ASCII.GetString(head[8..]);
            if (brand is "heic" or "heix" or "heim" or "heis" or "hevc" or "hevx" or "mif1" or "msf1") return ".heic";
        }
        return null;
    }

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
            if (!PhoneCharacters.IsMatch(phone) || digits < 7 || digits > 20 || phone.Length > MaxPhoneLength)
            {
                errors["contactPhone"] = [$"Contact phone must have 7 to 20 digits, only digits, spaces, +, -, ( and ), and at most {MaxPhoneLength} characters."];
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
        else
        {
            using var content = request.Photo.OpenReadStream();
            var detected = AllowedPhotoTypes.Contains(request.Photo.ContentType ?? "") ? DetectExtension(content) : null;
            if (detected is null) errors["photo"] = ["Photo must be a JPEG, PNG, WebP or HEIC image."];
            else extension = detected;
        }

        return errors;
    }
}
