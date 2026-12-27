/// <summary>Query string of GET /found-pets (specs 0009, 0012).</summary>
public class ListFoundPetsQuery
{
    public double? MinLat { get; set; }
    public double? MinLng { get; set; }
    public double? MaxLat { get; set; }
    public double? MaxLng { get; set; }
    public DateTimeOffset? Since { get; set; }
    public string? Kind { get; set; }
    public string? Species { get; set; }

    public bool HasBox => MinLat is not null;
    public ReportKind? ParsedKind { get; private set; }
    public PetSpecies? ParsedSpecies { get; private set; }

    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();

        if (!string.IsNullOrEmpty(Kind))
        {
            if (EnumNames.TryParse<ReportKind>(Kind, out var kind)) ParsedKind = kind;
            else errors["kind"] = [$"Kind must be one of: {string.Join(", ", Enum.GetNames<ReportKind>())}"];
        }
        if (!string.IsNullOrEmpty(Species))
        {
            if (EnumNames.TryParse<PetSpecies>(Species, out var species)) ParsedSpecies = species;
            else errors["species"] = [$"Species must be one of: {string.Join(", ", Enum.GetNames<PetSpecies>())}"];
        }

        double?[] box = [MinLat, MinLng, MaxLat, MaxLng];

        if (box.Any(v => v is null) && box.Any(v => v is not null))
        {
            errors["box"] = ["Give all of minLat, minLng, maxLat and maxLng, or none of them."];
            return errors;
        }
        if (!HasBox) return errors;

        if (box.Any(v => !double.IsFinite(v!.Value)))
        {
            errors["box"] = ["minLat, minLng, maxLat and maxLng must be numbers."];
            return errors;
        }

        if (MinLat is < -90 or > 90 || MaxLat is < -90 or > 90)
        {
            errors["latitude"] = ["minLat and maxLat must be between -90 and 90."];
        }
        if (MinLng is < -180 or > 180 || MaxLng is < -180 or > 180)
        {
            errors["longitude"] = ["minLng and maxLng must be between -180 and 180."];
        }
        if (MinLat > MaxLat)
        {
            errors["box"] = ["minLat must not be greater than maxLat."];
        }
        return errors;
    }
}
