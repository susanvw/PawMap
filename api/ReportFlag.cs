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

    /// <summary>Random id the app creates on first launch, so one device counts once per report.</summary>
    public required string DeviceId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
