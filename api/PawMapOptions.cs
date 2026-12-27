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

    /// <summary>
    /// Where to post a message when a report is hidden automatically, for example a Slack or Discord
    /// webhook (spec 0016). Secret: anyone with the address can post there.
    /// </summary>
    public string? AlertWebhookUrl { get; set; }

    /// <summary>Wait before trying a failed alert again; the second wait is twice as long.</summary>
    public TimeSpan AlertRetryDelay { get; set; } = TimeSpan.FromSeconds(5);

    public bool HasValidWebhook => string.IsNullOrEmpty(AlertWebhookUrl)
        || (Uri.TryCreate(AlertWebhookUrl, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps);
}

/// <summary>Limits on GET /found-pets (specs 0009, 0012).</summary>
public class ListOptions
{
    public int MaxResults { get; set; } = 200;
    public int DefaultDays { get; set; } = 30;
    public int LostDefaultDays { get; set; } = 60;
    public int MyReportsPageSize { get; set; } = 100;

    /// <summary>Whether a report is still on the public map.</summary>
    public bool IsListed(FoundPet p) => !p.Hidden && p.Status != ReportStatus.Reunited
        && p.CreatedAt >= DateTimeOffset.UtcNow.AddDays(-DaysFor(p.Kind));

    public int DaysFor(ReportKind kind) => kind == ReportKind.Lost ? LostDefaultDays : DefaultDays;
}

/// <summary>Automatic deletion of old reports (spec 0015).</summary>
public class RetentionOptions
{
    public bool Enabled { get; set; } = true;

    /// <summary>Reports are deleted this many days after they leave the map.</summary>
    public int DaysAfterListing { get; set; } = 90;
}
