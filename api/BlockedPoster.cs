/// <summary>A device the operator doesn't let post any more (spec 0017).</summary>
public class BlockedPoster
{
    public int Id { get; set; }

    /// <summary>The blocked reports' OwnerDeviceHash.</summary>
    public required string DeviceHash { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>A poster whose reports one device doesn't want to see (spec 0017).</summary>
public class HiddenPoster
{
    public required string ViewerHash { get; set; }
    public required string PosterHash { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
