/// <summary>Parses enum names from requests (spec 0016).</summary>
public static class EnumNames
{
    /// <summary>Only accepts a name, in any case. Enum.TryParse also takes numbers and "Dog,Cat".</summary>
    public static bool TryParse<T>(string? text, out T value) where T : struct, Enum
    {
        value = default;
        var name = Enum.GetNames<T>().FirstOrDefault(n => n.Equals(text?.Trim(), StringComparison.OrdinalIgnoreCase));
        return name is not null && Enum.TryParse(name, out value);
    }
}
