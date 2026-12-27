using System.Text.Json.Serialization;

public enum PetSpecies
{
    Dog,
    Cat,
    Other
}

/// <summary>Whether the poster found the pet or lost it (spec 0012).</summary>
public enum ReportKind
{
    Found,
    Lost
}

/// <summary>Report status (spec 0013). Reunited reports leave the public map.</summary>
public static class ReportStatus
{
    public const string Open = "Open";
    public const string Reunited = "Reunited";
}

/// <summary>A lost or found pet report. The table keeps its original name, FoundPets.</summary>
public class FoundPet
{
    public int Id { get; set; }
    public ReportKind Kind { get; set; } = ReportKind.Found;
    public PetSpecies Species { get; set; }

    /// <summary>Optional pet name, mainly for lost reports (spec 0012).</summary>
    public string? PetName { get; set; }

    public required string PhotoUrl { get; set; }

    /// <summary>Cloudinary public id, used to delete the photo. Null for local photos and older reports.</summary>
    public string? PhotoPublicId { get; set; }

    public string? Comment { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }

    /// <summary>Open or Reunited (ReportStatus).</summary>
    public required string Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>SHA-256 of the poster's device id (spec 0013). Null for reports made before that.</summary>
    public string? OwnerDeviceHash { get; set; }

    /// <summary>Random key the app sends with a report, so a resend can't create a duplicate (spec 0015).</summary>
    public string? SubmissionKey { get; set; }

    /// <summary>Optional public contact details (spec 0014).</summary>
    public string? ContactPhone { get; set; }
    public string? ContactEmail { get; set; }

    /// <summary>Hidden reports never appear in public endpoints (spec 0007).</summary>
    public bool Hidden { get; set; }

    /// <summary>When an admin last reviewed this report. Only flags after this count toward auto-hiding.</summary>
    public DateTimeOffset? ReviewedAt { get; set; }

    public List<ReportFlag> Flags { get; set; } = [];
}

/// <summary>The public shape of a report, as returned by GET /found-pets.</summary>
public record FoundPetResponse(
    int Id,
    ReportKind Kind,
    PetSpecies Species,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PetName,
    string PhotoUrl,
    string? Comment,
    double Latitude,
    double Longitude,
    string Status,
    DateTimeOffset CreatedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ContactPhone,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ContactEmail,
    bool HasContact,
    // Only set in GET /my-reports, for the poster's own hidden reports (spec 0015).
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? Hidden = null,
    // Only set in GET /my-reports: whether the report is still on the public map (spec 0016).
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? Listed = null)
{
    public static FoundPetResponse From(FoundPet p, ListOptions listing)
    {
        // Contact details stop being shared once the pet is home (spec 0014) or the report leaves the map (spec 0015).
        var shareContact = p.Status != ReportStatus.Reunited
            && p.CreatedAt >= DateTimeOffset.UtcNow.AddDays(-listing.DaysFor(p.Kind));
        return new(p.Id, p.Kind, p.Species, p.PetName, p.PhotoUrl, p.Comment, p.Latitude, p.Longitude,
            p.Status, p.CreatedAt,
            shareContact ? p.ContactPhone : null,
            shareContact ? p.ContactEmail : null,
            shareContact && (p.ContactPhone ?? p.ContactEmail) is not null);
    }

    /// <summary>For lists: says that there are contact details, but not what they are (spec 0016).</summary>
    public static FoundPetResponse WithoutContact(FoundPet p, ListOptions listing) =>
        From(p, listing) with { ContactPhone = null, ContactEmail = null };
}
