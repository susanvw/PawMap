/// <summary>Rate limits (spec 0006). Override with RateLimits__ReportsPer10Minutes etc.</summary>
public class RateLimitOptions
{
    public int ReportsPer10Minutes { get; set; } = 5;
    public int ReportsPerDay { get; set; } = 20;
    public int ReadsPerMinute { get; set; } = 120;
    public int FlagsPerHour { get; set; } = 10;
    public int OwnerActionsPerHour { get; set; } = 30;
    public int AdminPerMinute { get; set; } = 30;
}

/// <summary>Moderation (spec 0007). The admin key comes from ADMIN_API_KEY.</summary>
public class ModerationOptions
{
    /// <summary>Flags from this many different networks since the last review hide a report (spec 0015).</summary>
    public int AutoHideFlagCount { get; set; } = 3;
}

/// <summary>Limits on GET /found-pets (specs 0009, 0012).</summary>
public class ListOptions
{
    public int MaxResults { get; set; } = 200;
    public int DefaultDays { get; set; } = 30;
    public int LostDefaultDays { get; set; } = 60;

    public int DaysFor(ReportKind kind) => kind == ReportKind.Lost ? LostDefaultDays : DefaultDays;
}

/// <summary>Automatic deletion of old reports (spec 0015).</summary>
public class RetentionOptions
{
    public bool Enabled { get; set; } = true;

    /// <summary>Reports are deleted this many days after they leave the map.</summary>
    public int DaysAfterListing { get; set; } = 90;
}
