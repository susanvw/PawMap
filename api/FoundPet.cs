public enum PetSpecies
{
    Dog,
    Cat,
    Other
}

public class FoundPet
{
    public int Id { get; set; }
    public PetSpecies Species { get; set; }
    public required string PhotoUrl { get; set; }

    /// <summary>Cloudinary public id, used to delete the photo. Null for local photos and older reports.</summary>
    public string? PhotoPublicId { get; set; }

    public string? Comment { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public required string Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Hidden reports never appear in public endpoints (spec 0007).</summary>
    public bool Hidden { get; set; }

    /// <summary>When an admin last reviewed this report. Only flags after this count toward auto-hiding.</summary>
    public DateTimeOffset? ReviewedAt { get; set; }

    public List<ReportFlag> Flags { get; set; } = [];
}

/// <summary>The public shape of a report, as returned by GET /found-pets.</summary>
public record FoundPetResponse(
    int Id,
    PetSpecies Species,
    string PhotoUrl,
    string? Comment,
    double Latitude,
    double Longitude,
    string Status,
    DateTimeOffset CreatedAt)
{
    public static FoundPetResponse From(FoundPet p) =>
        new(p.Id, p.Species, p.PhotoUrl, p.Comment, p.Latitude, p.Longitude, p.Status, p.CreatedAt);
}
