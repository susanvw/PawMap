public enum FlagReason
{
    Spam,
    Inappropriate,
    WrongLocation,
    Other
}

/// <summary>A user's "report a problem" on a found pet (spec 0007).</summary>
public class ReportFlag
{
    public int Id { get; set; }
    public int FoundPetId { get; set; }
    public FoundPet? FoundPet { get; set; }
    public FlagReason Reason { get; set; }

    /// <summary>SHA-256 of the app's random install id, so one device counts once per report (spec 0015).</summary>
    public required string DeviceHash { get; set; }

    /// <summary>
    /// Keyed hash of the flagger's network address (spec 0015). Auto-hiding needs flags from
    /// different networks. Null for flags sent before that; those never count toward auto-hiding.
    /// </summary>
    public string? NetworkHash { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
