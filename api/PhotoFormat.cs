using System.Text;

/// <summary>Checks which image format an upload really is (spec 0015).</summary>
public static class PhotoFormat
{
    private static readonly HashSet<string> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/png", "image/webp", "image/heic",
    };

    public static bool IsAllowedType(string? contentType) => AllowedTypes.Contains(contentType ?? "");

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
}
