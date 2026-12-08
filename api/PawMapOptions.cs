/// <summary>Rate limits (spec 0006). Override with RateLimits__ReportsPer10Minutes etc.</summary>
public class RateLimitOptions
{
    public int ReportsPer10Minutes { get; set; } = 5;
    public int ReportsPerDay { get; set; } = 20;
    public int ReadsPerMinute { get; set; } = 120;
    public int FlagsPerHour { get; set; } = 10;
}

/// <summary>Moderation (spec 0007). The admin key comes from ADMIN_API_KEY.</summary>
public class ModerationOptions
{
    public int AutoHideFlagCount { get; set; } = 3;
}

/// <summary>Limits on GET /found-pets (spec 0009).</summary>
public class ListOptions
{
    public int MaxResults { get; set; } = 200;
    public int DefaultDays { get; set; } = 30;
}
