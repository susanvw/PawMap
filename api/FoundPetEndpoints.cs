using System.Security.Cryptography;
using System.Text;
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

        // Posters this device doesn't want to see (spec 0017).
        app.MapPost("/found-pets/{id:int}/hide-poster", HidePosterAsync);
        app.MapDelete("/hidden-posters", ShowHiddenPostersAsync);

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

    private static IResult DeviceIdRequired() => Results.ValidationProblem(new Dictionary<string, string[]>
    {
        ["deviceId"] = [$"The {DeviceIdHeader} header is required."],
    });

    /// <summary>Newest first. X-Truncated: true means there are older ones: ask again with ?before=(last id).</summary>
    private static async Task<IResult> MyReportsAsync(
        int? before, HttpRequest request, HttpResponse response, AppDbContext db, IOptions<ListOptions> listOptions,
        CancellationToken cancellationToken)
    {
        var hash = DeviceHash(request);
        if (hash is null) return DeviceIdRequired();

        var pageSize = listOptions.Value.MyReportsPageSize;
        var reports = await db.FoundPets.AsNoTracking()
            .Where(p => p.OwnerDeviceHash == hash && (before == null || p.Id < before))
            .OrderByDescending(p => p.Id)
            .Take(pageSize + 1)
            .ToListAsync(cancellationToken);
        response.Headers["X-Truncated"] = reports.Count > pageSize ? "true" : "false";

        // The poster always sees their own contact details, and is told when a report is hidden.
        return Results.Ok(reports.Take(pageSize).Select(p => FoundPetResponse.From(p, listOptions.Value) with
        {
            ContactPhone = p.ContactPhone,
            ContactEmail = p.ContactEmail,
            Hidden = p.Hidden ? true : null,
            Listed = listOptions.Value.IsListed(p),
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

    private static async Task<IResult> HidePosterAsync(
        int id, HttpRequest request, AppDbContext db, CancellationToken cancellationToken)
    {
        var viewer = DeviceHash(request);
        if (viewer is null) return DeviceIdRequired();

        var poster = await db.FoundPets.Where(p => p.Id == id && !p.Hidden).Select(p => p.OwnerDeviceHash)
            .FirstOrDefaultAsync(cancellationToken);
        if (poster is null) return Results.NotFound();
        if (poster == viewer)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["id"] = ["This is your own report."] });
        }

        // Repeats, also simultaneous ones, change nothing.
        await db.Database.ExecuteSqlAsync(
            $"""INSERT INTO "HiddenPosters" ("ViewerHash", "PosterHash", "CreatedAt") VALUES ({viewer}, {poster}, now()) ON CONFLICT DO NOTHING""",
            cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> ShowHiddenPostersAsync(
        HttpRequest request, AppDbContext db, CancellationToken cancellationToken)
    {
        var viewer = DeviceHash(request);
        if (viewer is null) return DeviceIdRequired();

        await db.HiddenPosters.Where(h => h.ViewerHash == viewer).ExecuteDeleteAsync(cancellationToken);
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

        // Before the photo is stored, so nothing from a blocked poster is kept (spec 0017).
        if (ownerHash is not null && await db.BlockedPosters.AnyAsync(b => b.DeviceHash == ownerHash, cancellationToken))
        {
            return Results.Problem(
                title: "Posting is blocked", detail: "This device can't post reports.",
                statusCode: StatusCodes.Status403Forbidden);
        }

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
            // If the connection drops during the commit, look whether the report was saved before
            // trying again (spec 0016). The photo address is unique to this request.
            await db.Database.CreateExecutionStrategy().ExecuteInTransactionAsync(
                token => db.SaveChangesAsync(acceptAllChangesOnSuccess: false, token),
                token => db.FoundPets.AsNoTracking().AnyAsync(p => p.PhotoUrl == photo.Url, token),
                cancellationToken);
            db.ChangeTracker.AcceptAllChanges();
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
        [AsParameters] ListFoundPetsQuery query, HttpRequest request, AppDbContext db, IOptions<ListOptions> listOptions, HttpResponse response,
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
        if (DeviceHash(request) is { } viewer)
        {
            pets = pets.Where(p => !db.HiddenPosters.Any(h => h.ViewerHash == viewer && h.PosterHash == p.OwnerDeviceHash));
        }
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

        return Results.Ok(results.Take(options.MaxResults).Select(p => FoundPetResponse.WithoutContact(p, options)));
    }

    private static async Task<IResult> FlagAsync(
        int id, CreateFlagRequest request, HttpContext http, AppDbContext db, NetworkHasher networkHasher,
        IOptions<ModerationOptions> moderation, ModerationAlerts alerts, ILoggerFactory loggerFactory, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        if (!EnumNames.TryParse<FlagReason>(request.Reason, out var reason))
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
            // The flag is already there: a simultaneous repeat, or our own first try before the
            // connection dropped. Count anyway, because that try may not have got that far.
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
            // Two last flags at once would both get here. Only one of them hides the report and sends the alert.
            var hidden = await db.FoundPets.Where(p => p.Id == id && !p.Hidden && p.ReviewedAt == foundPet.ReviewedAt)
                .ExecuteUpdateAsync(p => p.SetProperty(x => x.Hidden, true), cancellationToken);
            if (hidden == 0) return Results.NoContent();

            alerts.ReportHidden(id);
            loggerFactory.CreateLogger("PawMap.Moderation").LogWarning(
                "Report {ReportId} was hidden automatically after flags from {Networks} networks; please review it",
                id, networksSinceReview);
        }

        return Results.NoContent();
    }
}

public record CreateFlagRequest(string? Reason, string? DeviceId);

public record OwnerUpdateRequest(string? Status);
